using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Perenos.Core;

public enum UpdateOutcome
{
    UpToDate,
    NoAsset,
    Deferred,
    DownloadFailed,
    VerifyFailed,
    ApplyFailed,
    FallbackOpened,
    RestartRequested,
}

/// <summary>Installs a verified, staged update package; the caller exits when restart is requested.</summary>
public interface IUpdateApplier
{
    Task<UpdateOutcome> ApplyAsync(ReleaseAsset asset, string stagedPath, CancellationToken cancellationToken = default);
}

/// <summary>
/// Seamless update loop: check GitHub, download the package for this platform, verify its
/// SHA-256 against the release SHA256SUMS.txt, then apply it while the app is idle and
/// relaunch.
/// </summary>
public sealed class AutoUpdateService(
    UpdateChecker checker,
    AppPaths paths,
    string currentVersion,
    Func<bool> isBusy,
    IUpdateApplier applier)
{
    private sealed record StagedUpdate(ReleaseAsset Asset, string Path, string Sha256);

    private StagedUpdate? _stagedUpdate;
    private ReleaseAsset? _openedAsset;

    public UpdateOutcome LastOutcome { get; private set; } = UpdateOutcome.UpToDate;

    public async Task<UpdateOutcome> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        string? incompleteStaging = null;
        try
        {
            if (_stagedUpdate is { } staged)
            {
                if (File.Exists(staged.Path))
                {
                    if (isBusy())
                        return Finish(UpdateOutcome.Deferred);
                    if (!await HasExpectedChecksumAsync(staged, cancellationToken).ConfigureAwait(false))
                    {
                        ClearStagedUpdate();
                        return Finish(UpdateOutcome.VerifyFailed);
                    }
                    return await ApplyWhenIdleAsync(staged, cancellationToken).ConfigureAwait(false);
                }
                ClearStagedUpdate();
            }

            var release = await checker.CheckAppReleaseAsync(currentVersion, cancellationToken).ConfigureAwait(false);
            if (release is null)
                return Finish(UpdateOutcome.UpToDate);

            var platform = OperatingSystem.IsWindows() ? OSPlatform.Windows
                : OperatingSystem.IsLinux() ? OSPlatform.Linux
                : OSPlatform.OSX;
            var asset = UpdateChecker.SelectAsset(release, platform, paths.IsPortable, RuntimeInformation.ProcessArchitecture.ToString());
            if (asset is null)
                return Finish(UpdateOutcome.NoAsset);
            if (asset == _openedAsset)
                return Finish(UpdateOutcome.FallbackOpened);

            var sums = release.Assets.FirstOrDefault(a => a.Name == "SHA256SUMS.txt");
            var sumsText = sums is null ? null : await checker.DownloadTextAsync(sums.Url, cancellationToken).ConfigureAwait(false);
            var expected = sumsText is null ? null : UpdateChecker.Sha256For(sumsText, asset.Name);
            if (expected is null)
                return Finish(UpdateOutcome.VerifyFailed);

            incompleteStaging = Directory.CreateTempSubdirectory("PerenosUpdate-").FullName;
            var destination = Path.Combine(incompleteStaging, asset.Name);
            await checker.DownloadVerifiedAsync(asset.Url, expected, destination, cancellationToken).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(incompleteStaging, "SHA256SUMS.txt"), sumsText, cancellationToken).ConfigureAwait(false);
            var downloaded = new StagedUpdate(asset, destination, expected);
            _stagedUpdate = downloaded;
            incompleteStaging = null;
            return await ApplyWhenIdleAsync(downloaded, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or OperationCanceledException)
        {
            AppLog.Warn($"Auto-update stopped: {ex.Message}");
            return Finish(ex is InvalidDataException ? UpdateOutcome.VerifyFailed : UpdateOutcome.DownloadFailed);
        }
        finally
        {
            if (incompleteStaging is not null)
                DeleteStagingDirectory(incompleteStaging);
        }
    }

    private async Task<UpdateOutcome> ApplyWhenIdleAsync(StagedUpdate staged, CancellationToken cancellationToken)
    {
        if (isBusy())
            return Finish(UpdateOutcome.Deferred);
        cancellationToken.ThrowIfCancellationRequested();

        var outcome = await applier.ApplyAsync(staged.Asset, staged.Path, cancellationToken).ConfigureAwait(false);
        if (outcome == UpdateOutcome.FallbackOpened)
            _openedAsset = staged.Asset;
        return Finish(outcome);
    }

    private static async Task<bool> HasExpectedChecksumAsync(StagedUpdate staged, CancellationToken cancellationToken)
    {
        await using var file = File.OpenRead(staged.Path);
        var hash = await SHA256.HashDataAsync(file, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash).Equals(staged.Sha256, StringComparison.OrdinalIgnoreCase);
    }

    private void ClearStagedUpdate()
    {
        if (_stagedUpdate is { } staged)
            DeleteStagingDirectory(Path.GetDirectoryName(staged.Path)!);
        _stagedUpdate = null;
    }

    private static void DeleteStagingDirectory(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Debug($"Could not remove the update staging directory: {ex.Message}");
        }
    }

    private UpdateOutcome Finish(UpdateOutcome outcome)
    {
        LastOutcome = outcome;
        if (outcome is UpdateOutcome.RestartRequested or UpdateOutcome.FallbackOpened)
            _stagedUpdate = null;
        return outcome;
    }
}

/// <summary>Windows: silent Inno Setup upgrade (per-user, no UAC) or a staged portable swap.</summary>
public sealed class WindowsUpdateApplier(AppPaths paths) : IUpdateApplier
{
    public Task<UpdateOutcome> ApplyAsync(ReleaseAsset asset, string stagedPath, CancellationToken cancellationToken = default)
    {
        var staging = Path.GetDirectoryName(stagedPath)!;
        string script;
        if (asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            var extracted = Path.Combine(staging, "app");
            if (Directory.Exists(extracted))
                Directory.Delete(extracted, true);
            ZipFile.ExtractToDirectory(stagedPath, extracted);
            // The release ZIP carries a top-level Perenos folder; the swap source is inside it.
            script = BuildPortableScript(paths.AppDirectory, Path.Combine(extracted, "Perenos"), staging, Environment.ProcessId);
        }
        else
        {
            script = BuildInstallerScript(stagedPath, paths.AppDirectory, staging, Environment.ProcessId);
        }
        // The script lives outside the staging dir it deletes at the end.
        var scriptPath = Path.Combine(Path.GetDirectoryName(staging)!, $"apply-{Path.GetFileName(staging)}.cmd");
        return Task.FromResult(StartDetached(scriptPath, script));
    }

    internal static string BuildPortableScript(string app, string source, string staging, int pid) => $"""
        @echo off
        :wait
        tasklist /FI "PID eq {pid}" 2>nul | find "{pid}" >nul || goto swap
        timeout /t 1 /nobreak >nul
        goto wait
        :swap
        if not exist "{source}\Perenos.exe" exit /b 1
        if exist "{app}\Data" move /y "{app}\Data" "{source}\Data" >nul
        move /y "{app}" "{app}.old" >nul
        if not exist "{app}.old" exit /b 1
        move /y "{source}" "{app}" >nul
        if exist "{app}\Perenos.exe" goto ok
        move /y "{app}.old" "{app}" >nul
        exit /b 1
        :ok
        rd /s /q "{app}.old" 2>nul
        start "" "{app}\Perenos.exe"
        rd /s /q "{staging}" 2>nul
        del "%~f0"
        """;

    internal static string BuildInstallerScript(string stagedPath, string appDirectory, string staging, int pid) => $"""
        @echo off
        :wait
        tasklist /FI "PID eq {pid}" 2>nul | find "{pid}" >nul || goto install
        timeout /t 1 /nobreak >nul
        goto wait
        :install
        start "" /wait "{stagedPath}" /SILENT /SUPPRESSMSGBOXES /NORESTART
        start "" "{appDirectory.TrimEnd('\\')}\Perenos.exe"
        rd /s /q "{staging}" 2>nul
        del "%~f0"
        """;

    private static UpdateOutcome StartDetached(string scriptPath, string body)
    {
        File.WriteAllText(scriptPath, body);
        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            ArgumentList = { "/c", scriptPath },
            UseShellExecute = false,
            CreateNoWindow = true,
        });
        return UpdateOutcome.RestartRequested;
    }
}

/// <summary>macOS: mount the DMG, copy the bundle beside the running one, swap and relaunch.</summary>
public sealed class MacUpdateApplier : IUpdateApplier
{
    private readonly Action<string> _openPackage;

    public MacUpdateApplier() : this(OpenPackage)
    {
    }

    internal MacUpdateApplier(Action<string> openPackage) => _openPackage = openPackage;

    public Task<UpdateOutcome> ApplyAsync(ReleaseAsset asset, string stagedPath, CancellationToken cancellationToken = default)
    {
        // Development builds go through manual installation even when the update was deferred.
        if (asset.Name.EndsWith("-test.dmg", StringComparison.OrdinalIgnoreCase))
        {
            _openPackage(stagedPath);
            return Task.FromResult(UpdateOutcome.FallbackOpened);
        }

        var bundle = BundlePath();
        if (bundle is null)
            return Task.FromResult(UpdateOutcome.ApplyFailed);
        var script = BuildScript(stagedPath, bundle, Environment.ProcessId);
        var scriptPath = stagedPath + ".sh";
        File.WriteAllText(scriptPath, script);
        var psi = new ProcessStartInfo
        {
            FileName = "/bin/sh",
            ArgumentList = { scriptPath },
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(psi)!;
        // The swap must not race the running bundle; give the script a moment to fail fast.
        if (!process.WaitForExit(3000))
            return Task.FromResult(UpdateOutcome.RestartRequested);
        if (process.ExitCode == 0)
            return Task.FromResult(UpdateOutcome.RestartRequested);
        AppLog.Warn($"macOS update swap failed (exit {process.ExitCode}); opening the package for manual install.");
        _openPackage(stagedPath);
        return Task.FromResult(UpdateOutcome.FallbackOpened);
    }

    private static void OpenPackage(string path) =>
        Process.Start(new ProcessStartInfo { FileName = "/usr/bin/open", ArgumentList = { path }, UseShellExecute = false });

    internal static string BuildScript(string stagedPath, string bundle, int pid) => $"""
        #!/bin/sh
        mnt=$(mktemp -d)
        hdiutil attach -nobrowse -readonly -mountpoint "$mnt" "{stagedPath}" || exit 1
        src=$(find "$mnt" -maxdepth 1 -name '*.app' | head -1)
        if ! ditto "$src" "{bundle}.new"; then hdiutil detach "$mnt"; exit 1; fi
        hdiutil detach "$mnt"
        mv "{bundle}" "{bundle}.old" || exit 1
        if mv "{bundle}.new" "{bundle}"; then
          rm -rf "{bundle}.old"
        else
          mv "{bundle}.old" "{bundle}"
          open "{bundle}"
          exit 1
        fi
        while kill -0 {pid} 2>/dev/null; do sleep 0.3; done
        open "{bundle}"
        """;

    private static string? BundlePath()
    {
        var exe = Environment.ProcessPath;
        if (exe is null)
            return null;
        var macos = Directory.GetParent(exe);
        var contents = macos?.Parent;
        var bundle = contents?.Parent;
        return bundle is not null && bundle.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase) ? bundle.FullName : null;
    }
}

/// <summary>Linux: swaps a portable tar.gz installation in place or opens a system package for manual install.</summary>
public sealed class LinuxUpdateApplier : IUpdateApplier
{
    private readonly AppPaths _paths;
    private readonly Action<string> _openPackage;

    public LinuxUpdateApplier(AppPaths paths) : this(paths, OpenPackage)
    {
    }

    internal LinuxUpdateApplier(AppPaths paths, Action<string> openPackage)
    {
        _paths = paths;
        _openPackage = openPackage;
    }

    public Task<UpdateOutcome> ApplyAsync(ReleaseAsset asset, string stagedPath, CancellationToken cancellationToken = default)
    {
        if (!_paths.IsPortable || !asset.Name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase))
        {
            _openPackage(stagedPath);
            return Task.FromResult(UpdateOutcome.FallbackOpened);
        }

        var staging = Path.GetDirectoryName(stagedPath)!;
        var scriptPath = Path.Combine(Path.GetDirectoryName(staging)!, $"apply-{Path.GetFileName(staging)}.sh");
        var script = BuildPortableScript(_paths.AppDirectory, stagedPath, staging, Environment.ProcessId);
        File.WriteAllText(scriptPath, script);
        Process.Start(new ProcessStartInfo
        {
            FileName = "/bin/sh",
            ArgumentList = { scriptPath },
            UseShellExecute = false,
            CreateNoWindow = true,
        });
        return Task.FromResult(UpdateOutcome.RestartRequested);
    }

    internal static string BuildPortableScript(string app, string archive, string staging, int pid) => $"""
        #!/bin/sh
        while kill -0 {pid} 2>/dev/null; do sleep 0.3; done
        extracted="{staging}/app"
        rm -rf "$extracted"
        mkdir -p "$extracted"
        tar -xzf "{archive}" -C "$extracted" || exit 1
        src="$extracted/Perenos"
        if [ ! -x "$src/Perenos" ]; then exit 1; fi
        if [ -d "{app}/Data" ]; then mv "{app}/Data" "$src/Data"; fi
        if [ -f "{app}/portable.txt" ] && [ ! -f "$src/portable.txt" ]; then cp "{app}/portable.txt" "$src/portable.txt"; fi
        mv "{app}" "{app}.old" || exit 1
        if mv "$src" "{app}"; then
          rm -rf "{app}.old"
        else
          mv "{app}.old" "{app}"
          "{app}/Perenos" >/dev/null 2>&1 &
          exit 1
        fi
        "{app}/Perenos" >/dev/null 2>&1 &
        rm -rf "{staging}"
        rm -f "$0"
        """;

    private static void OpenPackage(string path) =>
        Process.Start(new ProcessStartInfo { FileName = "xdg-open", ArgumentList = { path }, UseShellExecute = false });
}