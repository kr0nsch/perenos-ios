using System.Collections.Concurrent;
using System.Globalization;
using System.Threading.Channels;
using Perenos.Core.Devices;
using Perenos.Core.Ipatool;
using Perenos.Core.Library;

namespace Perenos.Core.Transfer;

/// <summary>
/// Downloads each selected app from the App Store and installs it on the target iPhone.
/// The next app downloads while the previous one installs. Problems that would make every
/// remaining app fail (signed out, phone unplugged or untrusted) stop the whole run.
/// The same pipeline also saves apps for later (download only) and installs saved apps
/// (install only).
/// </summary>
public sealed class TransferRunner(IAppStoreClient ipatool, IDeviceService devices)
{
    /// <summary>
    /// Hidden folder inside the download folder where ipatool writes. Saved apps live next to
    /// it, so a download can never overwrite one (it may be the last copy of a removed app).
    /// </summary>
    public const string StagingFolderName = ".perenos-downloads";

    // Survives between runs so "Retry" does not download the same package twice.
    // Never reuse another Apple Account's package after switching users.
    private readonly ConcurrentDictionary<string, string> _downloaded = new();

    public Task RunAsync(
        IReadOnlyList<InstalledApp> apps,
        string targetUdid,
        TransferOptions options,
        Action<InstalledApp, TransferUpdate> report,
        CancellationToken cancellationToken) =>
        RunCoreAsync(apps, (app, update, token) => DownloadAsync(app, options, update, token),
            targetUdid, Staging(options.DownloadDirectory), report, cancellationToken);

    /// <summary>Downloads the apps into <see cref="TransferOptions.DownloadDirectory"/> to install later.</summary>
    public Task SaveAsync(
        IReadOnlyList<InstalledApp> apps,
        TransferOptions options,
        Action<InstalledApp, TransferUpdate> report,
        CancellationToken cancellationToken) =>
        RunCoreAsync(apps, (app, update, token) => DownloadAsync(app, options with { KeepDownloads = true }, update, token),
            targetUdid: null, Staging(options.DownloadDirectory), report, cancellationToken);

    /// <summary>Continues interrupted downloads and saves the packages to the library.</summary>
    public Task ResumeAsync(
        IReadOnlyList<PendingDownload> pending,
        TransferOptions options,
        Action<InstalledApp, TransferUpdate> report,
        CancellationToken cancellationToken)
    {
        var staging = Staging(options.DownloadDirectory);
        var entries = pending.ToDictionary(entry => entry.ToInstalledApp().PackageKey);
        return RunCoreAsync(pending.Select(entry => entry.ToInstalledApp()).ToList(), async (app, update, token) =>
        {
            var entry = entries[app.PackageKey];
            if (!IsStagedDownload(entry, staging))
                throw new InvalidDataException("The interrupted download is outside the staging folder.");
            if (entry.AccountKey is not null && entry.AccountKey != options.AccountKey)
                throw new IpatoolException(IpatoolErrorKind.AccountMismatch, "The download belongs to a different account.");

            var target = entry.TargetPath;
            var path = IsValidPackage(target, app, entry.ExternalVersionId)
                ? target
                : await DownloadAsync(app, options, update, token, entry).ConfigureAwait(false);
            var saved = KeepAsSaved(path, app, options.DownloadDirectory);
            DownloadJournal.Complete(options.DownloadDirectory, target);
            DeleteDownload(target + ".tmp");
            if (!string.Equals(path, target, PathComparison))
                DeleteDownload(target);
            return saved;
        }, targetUdid: null, staging, report, cancellationToken);
    }

    /// <summary>Installs apps saved earlier. Nothing is downloaded, so no Apple sign-in is needed.</summary>
    public Task InstallSavedAsync(
        IReadOnlyList<SavedApp> apps,
        string targetUdid,
        Action<InstalledApp, TransferUpdate> report,
        CancellationToken cancellationToken)
    {
        var files = apps.ToDictionary(a => a.BundleId, a => a.FilePath, StringComparer.Ordinal);
        return RunCoreAsync(apps.Select(a => a.ToInstalledApp()).ToList(), (app, _, _) =>
        {
            var path = files[app.BundleId];
            if (!File.Exists(path))
                throw new FileNotFoundException("The saved file is no longer there.", path);
            if (!IsValidPackage(path, app, app.ExternalVersionId, saved: true))
                throw new InvalidDataException("The saved file is damaged or holds a different app.");
            return Task.FromResult(path);
        }, targetUdid, stagingDirectory: null, report, cancellationToken);
    }

    /// <summary>
    /// Gets each app's package with <paramref name="acquire"/> and installs it on <paramref name="targetUdid"/>;
    /// with no target the app is finished as soon as its package is ready. Packages still in
    /// <paramref name="stagingDirectory"/> after installing were not kept and are deleted.
    /// </summary>
    private async Task RunCoreAsync(
        IReadOnlyList<InstalledApp> apps,
        Func<InstalledApp, Action<TransferUpdate>, CancellationToken, Task<string>> acquire,
        string? targetUdid,
        string? stagingDirectory,
        Action<InstalledApp, TransferUpdate> report,
        CancellationToken cancellationToken)
    {
        if (stagingDirectory is not null)
            CleanStaging(stagingDirectory);
        using var abort = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = abort.Token;
        var finished = new ConcurrentDictionary<string, bool>();
        var ready = Channel.CreateBounded<(InstalledApp App, string Path)>(new BoundedChannelOptions(1) { SingleReader = true, SingleWriter = true });

        void Finish(InstalledApp app, TransferUpdate update)
        {
            finished[app.PackageKey] = true;
            report(app, update);
        }

        void Fail(InstalledApp app, TransferFailure failure, string detail, bool fatal)
        {
            AppLog.Warn($"{app.PackageKey}: {failure}");
            Finish(app, new TransferUpdate(TransferStage.Failed, Failure: failure, Detail: detail));
            if (fatal)
                abort.Cancel();
        }

        foreach (var app in apps)
            report(app, new TransferUpdate(TransferStage.Waiting));

        var downloader = Task.Run(async () =>
        {
            try
            {
                foreach (var app in apps)
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        var path = await acquire(app, update => report(app, update), token).ConfigureAwait(false);
                        if (targetUdid is null)
                        {
                            Finish(app, new TransferUpdate(TransferStage.Completed, 1));
                            continue;
                        }

                        report(app, new TransferUpdate(TransferStage.ReadyToInstall));
                        await ready.Writer.WriteAsync((app, path), token).ConfigureAwait(false);
                    }
                    catch (IpatoolException ex)
                    {
                        var (failure, fatal) = Map(ex.Kind);
                        Fail(app, failure, ex.Message, fatal);
                    }
                    catch (FileNotFoundException ex)
                    {
                        Fail(app, TransferFailure.FileMissing, ex.Message, fatal: false);
                    }
                    catch (InvalidDataException ex)
                    {
                        Fail(app, TransferFailure.FileDamaged, ex.Message, fatal: false);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        AppLog.Error($"{app.BundleId}: download failed unexpectedly.", ex);
                        Fail(app, TransferFailure.Unknown, ex.Message, fatal: false);
                    }
                }
            }
            finally
            {
                ready.Writer.TryComplete();
            }
        }, CancellationToken.None);

        var installer = Task.Run(async () =>
        {
            await foreach (var (app, path) in ready.Reader.ReadAllAsync(token).ConfigureAwait(false))
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    var progress = new InlineProgress<InstallProgress>(p => report(app, new TransferUpdate(
                        p.Phase == InstallPhase.Uploading ? TransferStage.Uploading : TransferStage.Installing, p.Fraction)));
                    await devices.InstallAsync(targetUdid!, path, progress, token).ConfigureAwait(false);
                    Finish(app, new TransferUpdate(TransferStage.Completed, 1));
                    if (stagingDirectory is not null && IsInside(path, stagingDirectory))
                        DeleteDownload(path);
                }
                catch (DeviceOperationException ex)
                {
                    var (failure, fatal) = Map(ex.Kind);
                    Fail(app, failure, ex.Message, fatal);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    AppLog.Error($"{app.BundleId}: installation failed unexpectedly.", ex);
                    Fail(app, TransferFailure.InstallFailed, ex.Message, fatal: false);
                }
            }
        }, CancellationToken.None);

        try
        {
            await Task.WhenAll(downloader, installer).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            foreach (var app in apps.Where(a => !finished.ContainsKey(a.PackageKey)))
                report(app, new TransferUpdate(TransferStage.Canceled));
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    internal static string PackageFileName(InstalledApp app, string? externalVersionId)
    {
        var safeBundle = string.Concat(app.BundleId.Select(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));
        var safeExternalVersion = externalVersionId is null ? "" : SafeFilePart(externalVersionId);
        var id = (app.AppStoreId ?? 0).ToString(CultureInfo.InvariantCulture);
        return safeExternalVersion.Length == 0 ? $"{safeBundle}_{id}.ipa" : $"{safeBundle}_{id}_v{safeExternalVersion}.ipa";
    }

    private static string SafeFilePart(string value)
    {
        return string.Concat(value.Select(c => char.IsControl(c) || c is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*' ? '_' : c)).Trim(' ', '.');
    }

    private async Task<string> DownloadAsync(InstalledApp app, TransferOptions options, Action<TransferUpdate> report, CancellationToken token,
        PendingDownload? pending = null)
    {
        var externalVersion = pending is null
            ? options.VersionPolicy == VersionPolicy.SameAsSource ? app.ExternalVersionId : app.LatestExternalVersionId
            : pending.ExternalVersionId;
        var downloadFolder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.DownloadDirectory));
        var cacheKey = $"{options.AccountKey}|{downloadFolder}|{app.AppStoreId ?? 0}|{app.BundleId}|{externalVersion}";
        if (pending is null && _downloaded.TryGetValue(cacheKey, out var known) && IsValidPackage(known, app, externalVersion))
        {
            AppLog.Info($"{app.PackageKey}: using the package already downloaded.");
            var reused = options.KeepDownloads ? KeepAsSaved(known, app, downloadFolder) : known;
            if (IsInside(known, Staging(downloadFolder)))
                DownloadJournal.Complete(downloadFolder, known);
            return reused;
        }

        var staging = Staging(downloadFolder);
        var folder = Directory.CreateDirectory(staging);
        if (folder.LinkTarget is not null)
            throw new InvalidDataException("The staging folder may not be a symbolic link.");
        folder.Attributes |= FileAttributes.Hidden;
        // A request for "latest" can name a different build after a restart. Its old bytes cannot be resumed safely.
        var target = pending is not null && !string.IsNullOrEmpty(externalVersion)
            ? pending.TargetPath
            : Path.Combine(staging, $"{Path.GetFileNameWithoutExtension(PackageFileName(app, externalVersion))}_{Guid.NewGuid():N}.ipa");

        report(new TransferUpdate(TransferStage.Downloading));
        var progress = new InlineProgress<DownloadProgress>(p => report(p.Phase == DownloadPhase.Finalizing
            ? new TransferUpdate(TransferStage.Preparing, null, p.BytesReceived)
            : new TransferUpdate(TransferStage.Downloading, p.Fraction, p.BytesReceived)));

        var request = new DownloadRequest(app.AppStoreId ?? 0, app.BundleId, target, externalVersion, pending is null && options.AcquireFreeLicenses);
        AppLog.Info($"{app.PackageKey}: downloading{(externalVersion is null ? "" : $" version {externalVersion}")}.");
        if (pending is null)
            DownloadJournal.Record(downloadFolder, new PendingDownload(app.AppStoreId ?? 0, app.BundleId, app.Name, app.Version, externalVersion, target, options.AccountKey));
        try
        {
            var path = await ipatool.DownloadAsync(request, progress, token).ConfigureAwait(false);
            if (!string.Equals(Path.GetFullPath(path), Path.GetFullPath(target), PathComparison)
                || new FileInfo(target).LinkTarget is not null)
                throw new InvalidDataException("The package is not at the requested staging path.");
            if (!IsValidPackage(target, app, externalVersion))
            {
                DeleteDownload(target);
                throw new IpatoolException(IpatoolErrorKind.Unknown, "The downloaded package is not the expected licensed app.");
            }

            _downloaded[cacheKey] = target;
            if (pending is not null)
                return target;
            var result = options.KeepDownloads ? KeepAsSaved(target, app, downloadFolder) : target;
            DownloadJournal.Complete(downloadFolder, target);
            return result;
        }
        catch
        {
            if (pending is null && !File.Exists(target) && !File.Exists(target + ".tmp"))
                DownloadJournal.Complete(downloadFolder, target);
            throw;
        }
    }

    /// <summary>Interrupted downloads from a previous run that can be resumed.</summary>
    public static IReadOnlyList<PendingDownload> ScanPending(string downloadDirectory, string? accountKey = null)
    {
        var staging = Staging(downloadDirectory);
        return Enumerable.Reverse(DownloadJournal.Load(downloadDirectory))
            .Where(entry => accountKey is null || entry.AccountKey is null || accountKey == entry.AccountKey)
            .Where(entry => IsStagedDownload(entry, staging))
            .Where(entry => File.Exists(entry.TargetPath) || File.Exists(entry.TargetPath + ".tmp"))
            .DistinctBy(entry => entry.ToInstalledApp().PackageKey)
            .ToList();
    }

    private static string Staging(string downloadDirectory) => Path.Combine(downloadDirectory, StagingFolderName);

    private static StringComparison PathComparison => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static bool IsStagedDownload(PendingDownload entry, string staging)
    {
        if (string.IsNullOrWhiteSpace(entry.TargetPath) || !Path.IsPathFullyQualified(entry.TargetPath)
            || (entry.AppId <= 0 && string.IsNullOrWhiteSpace(entry.BundleId)))
            return false;
        try
        {
            return string.Equals(Path.GetExtension(entry.TargetPath), ".ipa", StringComparison.OrdinalIgnoreCase)
                && string.Equals(Path.GetDirectoryName(Path.GetFullPath(entry.TargetPath)), Path.GetFullPath(staging), PathComparison)
                && new FileInfo(entry.TargetPath).LinkTarget is null
                && new FileInfo(entry.TargetPath + ".tmp").LinkTarget is null
                && new DirectoryInfo(staging).LinkTarget is null;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }

    private static bool IsInside(string path, string folder) =>
        Path.GetFullPath(path).StartsWith(Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, PathComparison);

    /// <summary>Removes leftovers of stopped downloads, keeping packages a retry can still use.</summary>
    private void CleanStaging(string staging)
    {
        if (!Directory.Exists(staging) || new DirectoryInfo(staging).LinkTarget is not null)
            return;
        var keep = new HashSet<string>(_downloaded.Values.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
        // Keep interrupted downloads (and their .tmp) so a restart can resume them.
        var directory = Path.GetDirectoryName(staging)!;
        if (!DownloadJournal.TryLoad(directory, out var journal))
            return;
        foreach (var pending in journal.Where(entry => IsStagedDownload(entry, staging)))
        {
            keep.Add(Path.GetFullPath(pending.TargetPath));
            keep.Add(Path.GetFullPath(pending.TargetPath + ".tmp"));
        }

        foreach (var file in Directory.EnumerateFiles(staging))
        {
            if (keep.Contains(Path.GetFullPath(file)) || !IsGeneratedDownload(file))
                continue;
            try
            {
                File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppLog.Debug($"Could not remove {Path.GetFileName(file)}: {ex.Message}");
            }
        }
    }

    private static bool IsGeneratedDownload(string path)
    {
        var name = Path.GetFileName(path);
        if (name.EndsWith(".tmp", StringComparison.Ordinal))
            name = name[..^4];
        return name.EndsWith(".ipa", StringComparison.Ordinal) && name.Length > 37
            && name[^37] == '_' && Guid.TryParseExact(name.AsSpan(name.Length - 36, 32), "N", out _);
    }

    /// <summary>File name for an app saved to install later, readable in Explorer: "Name 1.2.3.ipa".</summary>
    internal static string SavedFileName(string name, string version, string bundleId, int copy = 1)
    {
        var clean = SafeFilePart(name);
        if (clean.Length == 0)
            clean = SafeFilePart(bundleId);
        var suffix = copy > 1 ? $" ({copy})" : "";
        var maxNameLength = 80 - suffix.Length;
        if (clean.Length > maxNameLength)
            clean = clean[..maxNameLength].TrimEnd();
        clean += suffix;
        var safeVersion = SafeFilePart(version);
        return safeVersion.Length == 0 ? $"{clean}.ipa" : $"{clean} {safeVersion}.ipa";
    }

    /// <summary>
    /// Moves a fresh download out of staging without replacing any library file. Two builds
    /// or two purchasers can have identical display names and versions.
    /// </summary>
    private string KeepAsSaved(string path, InstalledApp app, string folder)
    {
        var staging = Staging(folder);
        if (!IsInside(path, staging))
            return path;

        var version = IpaPackage.Read(path).Version;
        var target = Path.Combine(folder, SavedFileName(app.Name, version, app.BundleId));
        for (var n = 2; Path.Exists(target); n++)
            target = Path.Combine(folder, SavedFileName(app.Name, version, app.BundleId, copy: n));

        File.Move(path, target);
        foreach (var (key, value) in _downloaded)
        {
            if (string.Equals(value, path, StringComparison.OrdinalIgnoreCase))
                _downloaded[key] = target;
        }

        return target;
    }

    private static bool IsValidPackage(string path, InstalledApp app, string? externalVersion, bool saved = false)
    {
        if (!File.Exists(path))
            return false;
        try
        {
            var package = IpaPackage.Read(path);
            if (package.Sinf is not { Length: > 0 } || (!saved && package.ITunesMetadata is not { Length: > 0 }))
                return false;
            if (!string.IsNullOrEmpty(externalVersion) && package.ExternalVersionId is not null && package.ExternalVersionId != externalVersion)
                return false;
            if (saved && !string.IsNullOrEmpty(app.Version) && package.Version != app.Version)
                return false;
            if (app.BundleId.Length == 0)
                return app.AppStoreId is not > 0 || package.AppStoreId == app.AppStoreId;

            return package.BundleId == app.BundleId
                && (app.AppStoreId is not > 0 || package.AppStoreId is null || package.AppStoreId == app.AppStoreId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            AppLog.Warn($"Ignoring unreadable package {Path.GetFileName(path)}: {ex.Message}");
            return false;
        }
    }

    private void DeleteDownload(string path)
    {
        try
        {
            File.Delete(path);
            foreach (var (key, value) in _downloaded)
            {
                if (string.Equals(value, path, StringComparison.OrdinalIgnoreCase))
                    _downloaded.TryRemove(key, out _);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The install has already succeeded; a locked temporary file must not turn it into a failure.
            AppLog.Warn($"Could not delete {Path.GetFileName(path)}.", ex);
        }
    }

    private static (TransferFailure Failure, bool Fatal) Map(IpatoolErrorKind kind) => kind switch
    {
        IpatoolErrorKind.NotSignedIn or IpatoolErrorKind.SessionExpired or IpatoolErrorKind.ToolMissing => (TransferFailure.NotSignedIn, true),
        IpatoolErrorKind.AccountMismatch => (TransferFailure.AccountMismatch, false),
        IpatoolErrorKind.LicenseRequired => (TransferFailure.NotPurchased, false),
        IpatoolErrorKind.PaidAppNotSupported or IpatoolErrorKind.SubscriptionRequired => (TransferFailure.PaidApp, false),
        IpatoolErrorKind.AppNotFound or IpatoolErrorKind.TemporarilyUnavailable => (TransferFailure.NotAvailable, false),
        IpatoolErrorKind.Network => (TransferFailure.Network, false),
        _ => (TransferFailure.Unknown, false),
    };

    private static (TransferFailure Failure, bool Fatal) Map(DeviceErrorKind kind) => kind switch
    {
        DeviceErrorKind.Disconnected or DeviceErrorKind.ServiceUnavailable => (TransferFailure.DeviceDisconnected, true),
        DeviceErrorKind.NotTrusted or DeviceErrorKind.TrustDenied => (TransferFailure.NotTrusted, true),
        DeviceErrorKind.Locked => (TransferFailure.DeviceLocked, true),
        DeviceErrorKind.OsTooOld => (TransferFailure.OsTooOld, false),
        DeviceErrorKind.NotEnoughSpace => (TransferFailure.NotEnoughSpace, true),
        DeviceErrorKind.InstallFailed => (TransferFailure.InstallFailed, false),
        _ => (TransferFailure.Unknown, false),
    };

    private sealed class InlineProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}
