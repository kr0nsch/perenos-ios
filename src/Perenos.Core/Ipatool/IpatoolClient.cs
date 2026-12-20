using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Perenos.Core.Ipatool;

[JsonSerializable(typeof(string[]))]
internal sealed partial class IpatoolRequestJsonContext : JsonSerializerContext;

/// <summary>
/// Runs the bundled open-source ipatool (https://github.com/majd/ipatool) to sign in to the
/// App Store and download app packages that the signed-in Apple Account is licensed for.
/// </summary>
/// <remarks>
/// ipatool keeps its session under the user's home folder, so every process gets a private
/// home. Only one ipatool process runs at a time because they share the
/// cookie jar and keychain files.
/// </remarks>
public sealed class IpatoolClient : IAppStoreClient
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(5);

    private readonly string _executable;
    private sealed class Session(string home)
    {
        internal string Home { get; } = home;
        internal string? Passphrase { get; set; }
    }

    private volatile Session _session;
    private readonly Func<string>? _passphraseFactory;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public IpatoolClient(string executable, string home)
        : this(executable, home, null)
    {
    }

    internal IpatoolClient(string executable, string home, Func<string>? passphraseFactory)
    {
        _executable = executable;
        _session = new Session(home);
        _passphraseFactory = passphraseFactory;
    }

    public bool IsAvailable => File.Exists(_executable);

    /// <summary>Points the client at another Apple Account's private home (multi-account switching).</summary>
    public void UseHome(string home) => _session = new Session(home);

    /// <summary>Returns the signed-in account, or null when nobody is signed in.</summary>
    public async Task<IpatoolAccount?> GetAccountAsync(CancellationToken cancellationToken = default)
    {
        var output = await RunAsync(["auth", "info"], interactive: false, onSegment: null, CommandTimeout, cancellationToken).ConfigureAwait(false);
        if (output.SuccessEvent is { } ok)
            return new IpatoolAccount(IpatoolOutput.GetString(ok, "email") ?? "", IpatoolOutput.GetString(ok, "name") ?? "");

        var kind = IpatoolOutput.Classify(output.Error);
        if (kind == IpatoolErrorKind.NotSignedIn)
            return null;
        throw new IpatoolException(kind, output.Error ?? "ipatool did not report the account state.");
    }

    public async Task<LoginResult> LoginAsync(string email, string password, string? authCode, CancellationToken cancellationToken = default)
    {
        List<string> args = ["auth", "login", "--email", email, "--password", password];
        if (!string.IsNullOrWhiteSpace(authCode))
            args.AddRange(["--auth-code", authCode.Trim()]);

        // The first login can take a few minutes while ipatool prepares its device identity.
        var output = await RunAsync(args, interactive: false, onSegment: null, TimeSpan.FromMinutes(10), cancellationToken).ConfigureAwait(false);
        if (output.SuccessEvent is { } ok)
        {
            var account = new IpatoolAccount(IpatoolOutput.GetString(ok, "email") ?? email, IpatoolOutput.GetString(ok, "name") ?? "");
            AppLog.Info("Signed in to the App Store.");
            return new LoginResult(LoginStatus.SignedIn, account);
        }

        if (output.Messages.Any(m => m.Contains("2FA code is required", StringComparison.OrdinalIgnoreCase)))
            return new LoginResult(LoginStatus.CodeRequired);

        var error = output.Error ?? "Sign-in failed.";
        AppLog.Warn($"App Store sign-in failed: {IpatoolOutput.Classify(error)}.");
        return new LoginResult(LoginStatus.Failed, Error: error);
    }

    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        var output = await RunAsync(["auth", "revoke"], interactive: false, onSegment: null, CommandTimeout, cancellationToken).ConfigureAwait(false);
        if (!output.Succeeded && IpatoolOutput.Classify(output.Error) != IpatoolErrorKind.NotSignedIn)
            throw new IpatoolException(IpatoolOutput.Classify(output.Error), output.Error ?? "Sign-out failed.");
        AppLog.Info("Signed out of the App Store.");
    }

    /// <summary>Reads the account's complete iPhone purchase history, including delisted apps.</summary>
    public Task<IReadOnlyList<OwnedApp>> GetOwnedAppsAsync(CancellationToken cancellationToken = default) =>
        CollectOwnedAppsAsync(async (page, token) =>
        {
            var output = await RunAsync(
                ["list-purchases", "--platform", "iphone", "--max-results", "100", "--page", page.ToString(CultureInfo.InvariantCulture)],
                interactive: false, onSegment: null, TimeSpan.FromMinutes(5), token).ConfigureAwait(false);
            var result = output.Events.Select(IpatoolOutput.ReadOwnedAppsPage).LastOrDefault(pageResult => pageResult is not null);
            if (result is not null)
                return result;

            var error = output.Error ?? "ipatool returned no purchase history.";
            throw new IpatoolException(IpatoolOutput.Classify(error), error);
        }, cancellationToken);

    internal static async Task<IReadOnlyList<OwnedApp>> CollectOwnedAppsAsync(
        Func<int, CancellationToken, Task<OwnedAppsPage>> readPage, CancellationToken cancellationToken = default)
    {
        const int pageSize = 100;
        var apps = new Dictionary<long, OwnedApp>();
        int? expectedTotal = null;
        for (var page = 1; ; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await readPage(page, cancellationToken).ConfigureAwait(false);
            if (result.Page != page || result.TotalCount < 0 || expectedTotal is not null && result.TotalCount != expectedTotal)
                throw new IpatoolException(IpatoolErrorKind.Unknown, "ipatool returned an inconsistent purchase-history page.");
            expectedTotal = result.TotalCount;
            foreach (var app in result.Apps)
                apps[app.AppId] = app;

            var lastPage = Math.Max(1, (int)((result.TotalCount + (long)pageSize - 1) / pageSize));
            if (page < lastPage)
            {
                if (result.Apps.Count == 0)
                    throw new IpatoolException(IpatoolErrorKind.Unknown, "ipatool returned an incomplete purchase history.");
                continue;
            }

            if (apps.Count != result.TotalCount)
                throw new IpatoolException(IpatoolErrorKind.Unknown, "ipatool returned an incomplete purchase history.");
            return apps.Values.ToList();
        }
    }

    public async Task<string> GetLatestVersionIdAsync(long appId, CancellationToken cancellationToken = default)
    {
        var output = await RunAsync(
            ["list-versions", "--app-id", appId.ToString(CultureInfo.InvariantCulture), "--platform", "iphone"],
            interactive: false, onSegment: null, TimeSpan.FromMinutes(5), cancellationToken).ConfigureAwait(false);
        var version = output.Events.Select(IpatoolOutput.GetLatestVersionId).LastOrDefault(versionId => !string.IsNullOrEmpty(versionId));
        if (version is not null)
            return version;

        var error = output.Error ?? "ipatool returned no version identifiers.";
        throw new IpatoolException(IpatoolOutput.Classify(error), error);
    }

    /// <summary>All downloadable builds of an app, oldest first (ipatool list-versions).</summary>
    public async Task<IReadOnlyList<string>> GetVersionsAsync(long appId, CancellationToken cancellationToken = default)
    {
        var output = await RunAsync(
            ["list-versions", "--app-id", appId.ToString(CultureInfo.InvariantCulture), "--platform", "iphone"],
            interactive: false, onSegment: null, TimeSpan.FromMinutes(5), cancellationToken).ConfigureAwait(false);
        var ids = output.Events.Select(IpatoolOutput.ReadVersionIds).LastOrDefault(list => list is not null);
        if (ids is not null)
            return ids;

        var error = output.Error ?? "ipatool returned no version identifiers.";
        throw new IpatoolException(IpatoolOutput.Classify(error), error);
    }

    /// <summary>Display version, release date and minimum iOS of one build, without downloading it.</summary>
    public async Task<AppVersionInfo> GetVersionMetadataAsync(long appId, string externalVersionId, CancellationToken cancellationToken = default)
    {
        var output = await RunAsync(
            ["get-version-metadata", "--app-id", appId.ToString(CultureInfo.InvariantCulture), "--external-version-id", externalVersionId, "--platform", "iphone"],
            interactive: false, onSegment: null, TimeSpan.FromMinutes(5), cancellationToken).ConfigureAwait(false);
        var metadata = output.Events.Select(IpatoolOutput.ReadVersionMetadata).LastOrDefault(info => info is not null);
        if (metadata is not null)
            return metadata;

        var error = output.Error ?? "ipatool returned no version metadata.";
        throw new IpatoolException(IpatoolOutput.Classify(error), error);
    }

    /// <summary>Downloads an IPA and returns the path of the finished file.</summary>
    public async Task<string> DownloadAsync(DownloadRequest request, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);

        List<string> args = ["download", "--output", request.OutputPath];
        if (request.AppId > 0)
            args.AddRange(["--app-id", request.AppId.ToString(CultureInfo.InvariantCulture)]);
        else
            args.AddRange(["--bundle-identifier", request.BundleId]);
        if (!string.IsNullOrEmpty(request.ExternalVersionId))
            args.AddRange(["--external-version-id", request.ExternalVersionId]);
        if (request.AcquireLicense)
            args.Add("--purchase");

        // ipatool only draws its progress bar in interactive mode. Every value it could prompt
        // for is included in the private request, then stdin is closed.
        var lastFraction = -1d;
        var tempFile = request.OutputPath + ".tmp";
        using var poll = new CancellationTokenSource();
        var pollTask = Task.Run(async () =>
        {
            while (!poll.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(400, poll.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                var bytes = TryGetLength(tempFile);
                var fraction = Volatile.Read(ref lastFraction);
                if (fraction >= 1.0)
                    progress?.Report(new DownloadProgress(DownloadPhase.Finalizing, 1.0, bytes));
                else if (bytes > 0)
                    progress?.Report(new DownloadProgress(DownloadPhase.Downloading, fraction < 0 ? null : fraction, bytes));
            }
        }, CancellationToken.None);

        IpatoolOutput output;
        try
        {
            output = await RunAsync(args, interactive: true, segment =>
            {
                if (IpatoolOutput.ParseProgressFraction(segment) is { } fraction)
                    Volatile.Write(ref lastFraction, fraction);
            }, timeout: null, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await poll.CancelAsync().ConfigureAwait(false);
            await pollTask.ConfigureAwait(false);
        }

        if (output.SuccessEvent is { } ok)
        {
            var path = IpatoolOutput.GetString(ok, "output");
            path = string.IsNullOrEmpty(path) ? request.OutputPath : Path.GetFullPath(path);
            if (!File.Exists(path))
                throw new IpatoolException(IpatoolErrorKind.Unknown, "ipatool reported success but the IPA file is missing.");
            return path;
        }

        var error = output.Error ?? "The download did not finish.";
        throw new IpatoolException(IpatoolOutput.Classify(error), error);
    }

    internal static void ConfigureEnvironment(IDictionary<string, string?> environment, string home)
    {
        var full = Path.GetFullPath(home);
        if (OperatingSystem.IsWindows())
        {
            var root = Path.GetPathRoot(full) ?? "";
            environment["HOMEDRIVE"] = root.Length >= 2 && root[1] == ':' ? full[..2] : "";
            environment["HOMEPATH"] = root.Length >= 2 && root[1] == ':' ? full[2..] : full;
        }
        else
        {
            environment["HOME"] = full;
        }

        // These would redirect (and migrate) ipatool's state away from our private folder.
        environment.Remove("XDG_STATE_HOME");
        environment.Remove("XDG_DATA_HOME");
    }

    private static long TryGetLength(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists ? info.Length : 0;
        }
        catch (IOException)
        {
            return 0;
        }
    }

    internal static ProcessStartInfo CreateStartInfo(string executable, string home)
    {
        var start = new ProcessStartInfo(executable)
        {
            ArgumentList = { "--perenos-stdin" },
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = home,
        };
        ConfigureEnvironment(start.Environment, home);
        return start;
    }

    internal static byte[] EncodeRequest(IReadOnlyList<string> args, bool interactive, string passphrase)
    {
        List<string> request = [.. args, "--format", "json"];
        if (!interactive)
            request.Add("--non-interactive");
        request.AddRange(["--keychain-passphrase", passphrase]);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(request.ToArray(), IpatoolRequestJsonContext.Default.StringArray);
        if (bytes.Length <= 64 * 1024)
            return bytes;
        CryptographicOperations.ZeroMemory(bytes);
        throw new IpatoolException(IpatoolErrorKind.Unknown, "The ipatool request is too large.");
    }

    private async Task<IpatoolOutput> RunAsync(IReadOnlyList<string> args, bool interactive, Action<string>? onSegment, TimeSpan? timeout, CancellationToken cancellationToken)
    {
        if (!IsAvailable)
            throw new IpatoolException(IpatoolErrorKind.ToolMissing, $"ipatool was not found at {_executable}.");

        // A queued request must never migrate to a different home after an account switch.
        var session = _session;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureCurrentSession();
            Directory.CreateDirectory(session.Home);
            var psi = CreateStartInfo(_executable, session.Home);
            // Resolved under _gate, so concurrent commands share one lookup; a failure is not
            // cached and the next command retries.
            var passphrase = session.Passphrase ??= _passphraseFactory?.Invoke() ?? KeychainPassphrase.GetOrCreate(session.Home);
            EnsureCurrentSession();

            // Log the verb only: arguments can contain the Apple Account password.
            AppLog.Info($"ipatool {(args[0] == "auth" ? $"auth {args[1]}" : args[0])}");

            using var process = new Process { StartInfo = psi };
            using var timeoutCts = timeout is { } t ? new CancellationTokenSource(t) : new CancellationTokenSource();
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
            var request = EncodeRequest(args, interactive, passphrase);
            try
            {
                try
                {
                    process.Start();
                    // The pinned engine reads exactly one request before producing any output.
                    // An incompatible executable must fail closed, never retry with CLI secrets.
                    using var input = process.StandardInput;
                    await input.BaseStream.WriteAsync(request, linked.Token).ConfigureAwait(false);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(request);
                }
                var output = new IpatoolOutput();
                var stderr = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
                var stdout = PumpAsync(process.StandardOutput, segment =>
                {
                    if (!output.TryAdd(segment))
                        onSegment?.Invoke(segment);
                });
                await process.WaitForExitAsync(linked.Token).ConfigureAwait(false);
                await Task.WhenAll(stdout, stderr).ConfigureAwait(false);
                if (output.Error is { } error)
                    AppLog.Warn($"ipatool error: {IpatoolOutput.Classify(error)}.");
                return output;
            }
            catch (OperationCanceledException)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                }

                if (cancellationToken.IsCancellationRequested)
                    throw;
                throw new IpatoolException(IpatoolErrorKind.Network, "ipatool did not respond in time.");
            }

        }
        finally
        {
            _gate.Release();
        }

        void EnsureCurrentSession()
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!ReferenceEquals(session, _session))
                throw new IpatoolException(IpatoolErrorKind.AccountMismatch, "The active Apple Account changed.");
        }
    }

    /// <summary>Splits output on both CR and LF so progress-bar redraws arrive as separate segments.</summary>
    private static async Task PumpAsync(StreamReader reader, Action<string> onSegment)
    {
        var buffer = new char[4096];
        var segment = new StringBuilder();
        int read;
        while ((read = await reader.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        {
            for (var i = 0; i < read; i++)
            {
                var c = buffer[i];
                if (c is '\r' or '\n')
                {
                    if (segment.Length > 0)
                    {
                        onSegment(segment.ToString());
                        segment.Clear();
                    }
                }
                else
                {
                    segment.Append(c);
                }
            }
        }

        if (segment.Length > 0)
            onSegment(segment.ToString());
    }
}
