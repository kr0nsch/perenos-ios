using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;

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
/// relaunch. Never installs an unverified or tampered package.
/// </summary>
public sealed class AutoUpdateService(
    UpdateChecker checker,
    AppPaths paths,
    string currentVersion,
    Func<bool> isBusy,
    IUpdateApplier applier)
{
    private string? _stagedPath;
    private ReleaseAsset? _stagedAsset;

    public UpdateOutcome LastOutcome { get; private set; } = UpdateOutcome.UpToDate;

    public async Task<UpdateOutcome> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (_stagedPath is not null && File.Exists(_stagedPath))
            {
                if (isBusy())
                    return Finish(UpdateOutcome.Deferred);
                return Finish(await applier.ApplyAsync(_stagedAsset!, _stagedPath, cancellationToken).ConfigureAwait(false));
            }

            var release = await checker.CheckAppReleaseAsync(currentVersion, cancellationToken).ConfigureAwait(false);
            if (release is null)
                return Finish(UpdateOutcome.UpToDate);

            var asset = UpdateChecker.SelectAsset(release, OperatingSystem.IsWindows(), paths.IsPortable, RuntimeInformation.ProcessArchitecture.ToString());
            if (asset is null)
                return Finish(UpdateOutcome.NoAsset);

            var sums = release.Assets.FirstOrDefault(a => a.Name == "SHA256SUMS.txt");
            var sumsText = sums is null ? null : await checker.DownloadTextAsync(sums.Url, cancellationToken).ConfigureAwait(false);
            var expected = sumsText is null ? null : UpdateChecker.Sha256For(sumsText, asset.Name);
            if (expected is null)
                return Finish(UpdateOutcome.VerifyFailed);

            var staging = Path.Combine(Path.GetTempPath(), "PerenosUpdate", release.Version);
            var destination = Path.Combine(staging, asset.Name);
            await checker.DownloadVerifiedAsync(asset.Url, expected, destination, cancellationToken).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(staging, "SHA256SUMS.txt"), sumsText, cancellationToken).ConfigureAwait(false);
            _stagedPath = destination;
            _stagedAsset = asset;

            if (isBusy())
                return Finish(UpdateOutcome.Deferred);
            // Ad-hoc test DMGs would raise Gatekeeper dialogs on relaunch; hand them to the
            // user instead of swapping silently. Stable (notarized) packages apply seamlessly.
            if (!OperatingSystem.IsWindows() && asset.Name.Contains("-test", StringComparison.OrdinalIgnoreCase))
            {
                Process.Start(new ProcessStartInfo { FileName = "open", ArgumentList = { destination }, UseShellExecute = false });
                return Finish(UpdateOutcome.FallbackOpened);
            }
            return Finish(await applier.ApplyAsync(asset, destination, cancellationToken).ConfigureAwait(false));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or TaskCanceledException)
        {
            AppLog.Warn($"Auto-update stopped: {ex.Message}");
            return Finish(ex is InvalidDataException ? UpdateOutcome.VerifyFailed : UpdateOutcome.DownloadFailed);
        }
    }

    private UpdateOutcome Finish(UpdateOutcome outcome)
    {
        LastOutcome = outcome;
        if (outcome is UpdateOutcome.RestartRequested or UpdateOutcome.FallbackOpened)
        {
            _stagedPath = null;
            _stagedAsset = null;
        }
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
    public Task<UpdateOutcome> ApplyAsync(ReleaseAsset asset, string stagedPath, CancellationToken cancellationToken = default)
    {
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
        Process.Start(new ProcessStartInfo { FileName = "open", ArgumentList = { stagedPath }, UseShellExecute = false });
        return Task.FromResult(UpdateOutcome.FallbackOpened);
    }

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