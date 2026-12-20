using System.Diagnostics;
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
            await checker.DownloadVerifiedAsync(asset.Url, expected, destination, cancellationToken, asset.Size).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(incompleteStaging, "SHA256SUMS.txt"), sumsText, cancellationToken).ConfigureAwait(false);
            var downloaded = new StagedUpdate(asset, destination, expected);
            _stagedUpdate = downloaded;
            incompleteStaging = null;
            return await ApplyWhenIdleAsync(downloaded, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException
            or OperationCanceledException or System.Text.Json.JsonException or System.ComponentModel.Win32Exception)
        {
            AppLog.Warn($"Auto-update stopped: {ex.Message}");
            return Finish(ex switch
            {
                InvalidDataException or System.Text.Json.JsonException => UpdateOutcome.VerifyFailed,
                System.ComponentModel.Win32Exception => UpdateOutcome.ApplyFailed,
                _ => UpdateOutcome.DownloadFailed,
            });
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
public sealed class WindowsUpdateApplier(AppPaths paths, Func<bool>? isBusy = null) : IUpdateApplier
{
    internal Action<string> OpenArchive { get; init; } = path =>
        Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true })?.Dispose();

    public async Task<UpdateOutcome> ApplyAsync(ReleaseAsset asset, string stagedPath, CancellationToken cancellationToken = default)
    {
        var staging = Path.GetDirectoryName(stagedPath)!;
        PortableUpdate? update = null;
        try
        {
            if (asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                update = await PortableUpdate.PrepareAsync(paths.AppDirectory, stagedPath, windows: true, cancellationToken).ConfigureAwait(false);
            var manual = update?.NeedsManualInstall == true;
            cancellationToken.ThrowIfCancellationRequested();
            var busy = isBusy?.Invoke() == true;
            if (busy || manual)
            {
                update?.DiscardPreparation();
                if (busy)
                    return UpdateOutcome.Deferred;
                OpenArchive(stagedPath);
                return UpdateOutcome.FallbackOpened;
            }
            var start = CreateHelper(staging, update is null ? InstallerScript : PortableScript, Environment.ProcessId);
            start.Environment["PERENOS_APP"] = Path.TrimEndingDirectorySeparator(paths.AppDirectory);
            start.Environment["PERENOS_SETUP"] = stagedPath;
            update?.Configure(start);
            using var helper = Process.Start(start) ?? throw new IOException("Could not start the Windows update helper.");
            return UpdateOutcome.RestartRequested;
        }
        catch
        {
            update?.DiscardPreparation();
            throw;
        }
    }

    internal static ProcessStartInfo CreateHelper(string staging, string script, int pid)
    {
        // Keep the command itself ASCII and path-free. The working directory is outside
        // both the application and its staging directory, so Windows can rename/remove them.
        var directory = Directory.GetParent(staging)!.FullName;
        var name = $"apply-{Guid.NewGuid():N}.cmd";
        File.WriteAllText(Path.Combine(directory, name), (WaitScript + "\n" + script).ReplaceLineEndings("\r\n"), System.Text.Encoding.ASCII);
        var start = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            ArgumentList = { "/d", "/v:off", "/c", name },
            WorkingDirectory = directory,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        start.Environment["PERENOS_STAGE"] = staging;
        start.Environment["PERENOS_PID"] = pid.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return start;
    }

    private const string WaitScript = """
        @echo off
        setlocal DisableDelayedExpansion
        :wait
        "%SystemRoot%\System32\tasklist.exe" /FI "PID eq %PERENOS_PID%" 2>nul | "%SystemRoot%\System32\find.exe" "%PERENOS_PID%" >nul || goto apply
        "%SystemRoot%\System32\timeout.exe" /t 1 /nobreak >nul 2>nul
        goto wait
        :apply
        """;

    internal const string PortableScript = """
        if not exist "%PERENOS_NEXT%\Perenos.exe" goto failed
        if not exist "%PERENOS_NEXT%\portable.txt" goto failed
        if exist "%PERENOS_NEXT%\Data" goto failed
        if exist "%PERENOS_PREVIOUS%" goto failed
        move "%PERENOS_APP%" "%PERENOS_PREVIOUS%" >nul || goto failed
        move "%PERENOS_NEXT%" "%PERENOS_APP%" >nul || goto restore
        if not exist "%PERENOS_APP%\Perenos.exe" goto undo
        if not exist "%PERENOS_PREVIOUS%\Data" goto success
        move "%PERENOS_PREVIOUS%\Data" "%PERENOS_APP%\Data" >nul || goto undo
        :success
        if exist "%PERENOS_PREVIOUS%\Data" exit /b 1
        rd /s /q "%PERENOS_PREVIOUS%" 2>nul
        rd "%PERENOS_WORK%" 2>nul
        start "" "%PERENOS_APP%\Perenos.exe"
        rd /s /q "%PERENOS_STAGE%" 2>nul
        (del "%~f0" & exit 0)
        :undo
        move "%PERENOS_APP%" "%PERENOS_NEXT%" >nul || exit /b 1
        :restore
        if exist "%PERENOS_APP%" exit /b 1
        move "%PERENOS_PREVIOUS%" "%PERENOS_APP%" >nul || exit /b 1
        :failed
        if exist "%PERENOS_APP%\Perenos.exe" start "" "%PERENOS_APP%\Perenos.exe"
        exit /b 1
        """;

    internal const string InstallerScript = """
        start "" /wait "%PERENOS_SETUP%" /SILENT /SUPPRESSMSGBOXES /NORESTART
        start "" "%PERENOS_APP%\Perenos.exe"
        rd /s /q "%PERENOS_STAGE%" 2>nul
        (del "%~f0" & exit 0)
        """;
}

/// <summary>macOS: mount the DMG, copy the bundle beside the running one, swap and relaunch.</summary>
public sealed class MacUpdateApplier : IUpdateApplier
{
    private readonly Action<string> _openPackage;
    private readonly Func<bool>? _isBusy;

    public MacUpdateApplier(Func<bool>? isBusy = null) : this(OpenPackage, isBusy)
    {
    }

    internal MacUpdateApplier(Action<string> openPackage, Func<bool>? isBusy = null)
    {
        _openPackage = openPackage;
        _isBusy = isBusy;
    }

    public async Task<UpdateOutcome> ApplyAsync(ReleaseAsset asset, string stagedPath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Ad-hoc builds always go through manual installation.
        if (asset.Name.EndsWith("-test.dmg", StringComparison.OrdinalIgnoreCase))
            return OpenManually(stagedPath);

        var bundle = BundlePath();
        if (bundle is null)
            return UpdateOutcome.ApplyFailed;

        var work = Path.Combine(Path.GetDirectoryName(bundle)!, $".perenos-update-{Guid.NewGuid():N}");
        var launched = false;
        try
        {
            Directory.CreateDirectory(work);
            using var prepare = Process.Start(Helper(PrepareScript, stagedPath, work))
                ?? throw new IOException("Could not start the macOS update preparation.");
            // Let the mount cleanup trap run even if a cancellation arrives during the copy.
            await prepare.WaitForExitAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (prepare.ExitCode != 0)
                return OpenManually(stagedPath);
            if (_isBusy?.Invoke() == true)
                return UpdateOutcome.Deferred;

            var pid = Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            using var swap = Process.Start(Helper(SwapScript, bundle, work, pid, stagedPath))
                ?? throw new IOException("Could not start the macOS update helper.");
            launched = true;
            return UpdateOutcome.RestartRequested;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            AppLog.Warn("macOS update preparation failed. Opening the verified package for manual installation.");
            return OpenManually(stagedPath);
        }
        finally
        {
            // After launch this folder can contain the user's original bundle.
            if (!launched && Directory.Exists(work))
            {
                try { Directory.Delete(work, recursive: true); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    AppLog.Debug("Could not remove the unpacked macOS update.");
                }
            }
        }
    }

    private UpdateOutcome OpenManually(string path)
    {
        if (_isBusy?.Invoke() == true)
            return UpdateOutcome.Deferred;
        _openPackage(path);
        return UpdateOutcome.FallbackOpened;
    }

    private static void OpenPackage(string path) =>
        Process.Start(new ProcessStartInfo { FileName = "/usr/bin/open", ArgumentList = { path }, UseShellExecute = false })?.Dispose();

    internal static ProcessStartInfo Helper(string script, params string[] arguments)
    {
        var start = new ProcessStartInfo
        {
            FileName = "/bin/sh",
            ArgumentList = { "-c", script.ReplaceLineEndings("\n"), "perenos-update" },
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        return start;
    }

    internal const string PrepareScript = """
        set -eu
        mnt=$(mktemp -d)
        trap 'hdiutil detach "$mnt" >/dev/null 2>&1 || true; rmdir "$mnt" 2>/dev/null || true' EXIT
        hdiutil attach -nobrowse -readonly -mountpoint "$mnt" "$1"
        dst="$2/Perenos.app"
        ditto "$mnt/Perenos.app" "$dst"
        [ -x "$dst/Contents/MacOS/Perenos" ] && [ -x "$dst/Contents/MacOS/tools/ipatool" ] || exit 1
        /usr/bin/codesign --verify --deep --strict "$dst"
        """;

    internal const string SwapScript = """
        set -u
        bundle=$1
        work=$2
        src="$work/Perenos.app"
        previous="$work/previous.app"
        while kill -0 "$3" 2>/dev/null; do sleep 0.3; done
        [ ! -e "$previous" ] && [ -x "$src/Contents/MacOS/Perenos" ] || { open "$bundle"; exit 1; }
        mv "$bundle" "$previous" || { open "$bundle"; exit 1; }
        if mv "$src" "$bundle"; then
          if open "$bundle"; then
            rm -rf "$previous"
            rmdir "$work" 2>/dev/null || true
            stage=$(dirname "$4")
            rm -f "$4" "$stage/SHA256SUMS.txt"
            rmdir "$stage" 2>/dev/null || true
            exit 0
          fi
          mv "$bundle" "$src" || exit 1
        fi
        [ ! -e "$bundle" ] && mv "$previous" "$bundle" || exit 1
        open "$bundle"
        exit 1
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
    private readonly Func<bool>? _isBusy;

    public LinuxUpdateApplier(AppPaths paths, Func<bool>? isBusy = null) : this(paths, OpenPackage, isBusy)
    {
    }

    internal LinuxUpdateApplier(AppPaths paths, Action<string> openPackage, Func<bool>? isBusy = null)
    {
        _paths = paths;
        _openPackage = openPackage;
        _isBusy = isBusy;
    }

    public async Task<UpdateOutcome> ApplyAsync(ReleaseAsset asset, string stagedPath, CancellationToken cancellationToken = default)
    {
        if (!_paths.IsPortable || !asset.Name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase))
        {
            _openPackage(stagedPath);
            return UpdateOutcome.FallbackOpened;
        }

        var update = await PortableUpdate.PrepareAsync(_paths.AppDirectory, stagedPath, windows: false, cancellationToken).ConfigureAwait(false);
        try
        {
            var manual = update.NeedsManualInstall;
            cancellationToken.ThrowIfCancellationRequested();
            var busy = _isBusy?.Invoke() == true;
            if (busy || manual)
            {
                update.DiscardPreparation();
                if (busy)
                    return UpdateOutcome.Deferred;
                _openPackage(stagedPath);
                return UpdateOutcome.FallbackOpened;
            }
            var staging = Path.GetDirectoryName(stagedPath)!;
            var scriptPath = Path.Combine(staging, "apply.sh");
            File.WriteAllText(scriptPath, PortableScript.ReplaceLineEndings("\n"));
            var start = new ProcessStartInfo
            {
                FileName = "/bin/sh",
                ArgumentList = { scriptPath, Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture), staging },
                WorkingDirectory = update.Work,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            update.Configure(start);
            using var helper = Process.Start(start) ?? throw new IOException("Could not start the Linux update helper.");
            return UpdateOutcome.RestartRequested;
        }
        catch
        {
            update.DiscardPreparation();
            throw;
        }
    }

    internal const string PortableScript = """
        #!/bin/sh
        set -u
        while kill -0 "$1" 2>/dev/null; do sleep 0.3; done
        app=$PERENOS_APP
        src=$PERENOS_NEXT
        previous=$PERENOS_PREVIOUS
        cd "$(dirname "$app")" || exit 1
        restart() {
          "$app/Perenos" >/dev/null 2>&1 &
          exit "$1"
        }
        [ -x "$src/Perenos" ] && [ -f "$src/portable.txt" ] && [ ! -e "$src/Data" ] && [ ! -e "$previous" ] || restart 1
        mv -T -- "$app" "$previous" || restart 1
        if mv -T -- "$src" "$app"; then
          if [ -x "$app/Perenos" ] && { [ ! -e "$previous/Data" ] || mv -T -- "$previous/Data" "$app/Data"; }; then
            if [ ! -e "$previous/Data" ]; then
              rm -rf -- "$previous"
            fi
            rmdir -- "$PERENOS_WORK" 2>/dev/null || true
            rm -rf -- "$2"
            restart 0
          fi
          mv -T -- "$app" "$src" || exit 1
        fi
        [ ! -e "$app" ] && mv -T -- "$previous" "$app" || exit 1
        restart 1
        """;

    private static void OpenPackage(string path) =>
        Process.Start(new ProcessStartInfo { FileName = "xdg-open", ArgumentList = { path }, UseShellExecute = false });
}
