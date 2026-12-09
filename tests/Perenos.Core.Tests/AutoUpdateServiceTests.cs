using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Perenos.Core;

namespace Perenos.Core.Tests;

public class AutoUpdateServiceTests
{
    private static readonly byte[] Payload = Encoding.UTF8.GetBytes("installer-payload");
    private static readonly string PayloadSha = Convert.ToHexString(SHA256.HashData(Payload)).ToLowerInvariant();
    private const string WindowsAsset = "Perenos-1.11.0-setup-x64.exe";
    private const string MacArm64Asset = "Perenos-1.11.0-macos-arm64.dmg";
    private const string MacX64Asset = "Perenos-1.11.0-macos-x64.dmg";
    private const string LinuxArm64Asset = "Perenos-1.11.0-linux-arm64.deb";
    private const string LinuxX64Asset = "Perenos-1.11.0-linux-x64.deb";
    private static readonly string ExpectedAsset = OperatingSystem.IsWindows()
        ? WindowsAsset
        : OperatingSystem.IsLinux()
            ? (RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? LinuxArm64Asset : LinuxX64Asset)
            : (RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? MacArm64Asset : MacX64Asset);

    [Fact]
    public async Task DownloadsVerifiesAndAppliesWhenIdle()
    {
        var applier = new RecordingApplier();
        var service = Create(applier, busy: false);

        var outcome = await service.RunOnceAsync();

        Assert.Equal(UpdateOutcome.RestartRequested, outcome);
        Assert.NotNull(applier.Applied);
        Assert.Equal(Payload, await File.ReadAllBytesAsync(applier.Applied!.Value.Path));
        Assert.Equal(PayloadSha, UpdateChecker.Sha256For(await File.ReadAllTextAsync(applier.Applied.Value.SumsPath), ExpectedAsset));
    }

    [Fact]
    public async Task TamperedPackageIsNeverApplied()
    {
        var applier = new RecordingApplier();
        var service = Create(applier, busy: false, payload: Encoding.UTF8.GetBytes("tampered"));

        var outcome = await service.RunOnceAsync();

        Assert.Equal(UpdateOutcome.VerifyFailed, outcome);
        Assert.Null(applier.Applied);
    }

    [Fact]
    public async Task BusyAppDefersAndAppliesStagedPackageWhenIdle()
    {
        var applier = new RecordingApplier();
        var busy = true;
        var handler = new RouteHandler();
        var service = Create(applier, () => busy, handler: handler);

        Assert.Equal(UpdateOutcome.Deferred, await service.RunOnceAsync());
        Assert.Null(applier.Applied);
        var requestsAfterDownload = handler.Requests;

        busy = false;
        Assert.Equal(UpdateOutcome.RestartRequested, await service.RunOnceAsync());
        Assert.NotNull(applier.Applied);
        Assert.Equal(requestsAfterDownload, handler.Requests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TestDmgUsesManualInstallEvenAfterDeferral(bool busy)
    {
        if (!OperatingSystem.IsMacOS())
            return;

        string? opened = null;
        var openCalls = 0;
        var applier = new MacUpdateApplier(path =>
        {
            opened = path;
            openCalls++;
        });
        var handler = new RouteHandler(testDmg: true);
        var service = Create(applier, () => busy, handler: handler);

        if (busy)
        {
            Assert.Equal(UpdateOutcome.Deferred, await service.RunOnceAsync());
            Assert.Null(opened);
            busy = false;
        }
        Assert.Equal(UpdateOutcome.FallbackOpened, await service.RunOnceAsync());
        Assert.NotNull(opened);
        Assert.EndsWith("-test.dmg", opened);
        Assert.Equal(Payload, await File.ReadAllBytesAsync(opened));

        var requestsAfterOpening = handler.Requests;
        Assert.Equal(UpdateOutcome.FallbackOpened, await service.RunOnceAsync());
        Assert.Equal(requestsAfterOpening + 1, handler.Requests);
        Assert.Equal(1, openCalls);
        Directory.Delete(Path.GetDirectoryName(opened)!, recursive: true);
    }

    [Fact]
    public async Task ModifiedStagedPackageIsRejectedOnRetry()
    {
        var applier = new RecordingApplier(UpdateOutcome.ApplyFailed);
        var service = Create(applier, busy: false);

        Assert.Equal(UpdateOutcome.ApplyFailed, await service.RunOnceAsync());
        Assert.NotNull(applier.Applied);
        await File.WriteAllTextAsync(applier.Applied.Value.Path, "changed after staging");

        Assert.Equal(UpdateOutcome.VerifyFailed, await service.RunOnceAsync());
        Assert.Equal(1, applier.ApplyCalls);
        Assert.False(File.Exists(applier.Applied.Value.Path));
    }

    [Fact]
    public async Task BusyAppKeepsStagedPackageWithoutRedownload()
    {
        var applier = new RecordingApplier();
        var handler = new RouteHandler();
        var service = Create(applier, () => true, handler: handler);

        Assert.Equal(UpdateOutcome.Deferred, await service.RunOnceAsync());
        var requestsAfterDownload = handler.Requests;

        Assert.Equal(UpdateOutcome.Deferred, await service.RunOnceAsync());
        Assert.Equal(requestsAfterDownload, handler.Requests);
        Assert.Null(applier.Applied);
    }

    [Fact]
    public async Task ReleaseWithoutChecksumsIsRejected()
    {
        var applier = new RecordingApplier();
        var service = Create(applier, busy: false, sums: false);

        Assert.Equal(UpdateOutcome.VerifyFailed, await service.RunOnceAsync());
        Assert.Null(applier.Applied);
    }

    [Fact]
    public async Task UpToDateReleaseDoesNothing()
    {
        var applier = new RecordingApplier();
        var handler = new RouteHandler(tag: "v1.10.2");
        var service = Create(applier, () => false, handler: handler);

        Assert.Equal(UpdateOutcome.UpToDate, await service.RunOnceAsync());
        Assert.Null(applier.Applied);
    }

    private static AutoUpdateService Create(
        IUpdateApplier applier,
        Func<bool> busy,
        RouteHandler? handler = null,
        byte[]? payload = null,
        bool sums = true)
    {
        handler ??= new RouteHandler(payload: payload, sums: sums);
        var dir = TestPaths.TempDirectory();
        var paths = new AppPaths(dir, false, Path.Combine(dir, "data"), Path.Combine(dir, "data", "Downloads"));
        return new AutoUpdateService(new UpdateChecker(new HttpClient(handler)), paths, "1.10.2", busy, applier);
    }

    private static AutoUpdateService Create(RecordingApplier applier, bool busy, byte[]? payload = null, bool sums = true) =>
        Create(applier, () => busy, payload: payload, sums: sums);

    private sealed class RecordingApplier(UpdateOutcome outcome = UpdateOutcome.RestartRequested) : IUpdateApplier
    {
        public (string Path, string SumsPath)? Applied { get; private set; }
        public int ApplyCalls { get; private set; }

        public Task<UpdateOutcome> ApplyAsync(ReleaseAsset asset, string stagedPath, CancellationToken cancellationToken = default)
        {
            ApplyCalls++;
            Applied = (stagedPath, Path.Combine(Path.GetDirectoryName(stagedPath)!, "SHA256SUMS.txt"));
            return Task.FromResult(outcome);
        }
    }

    private sealed class RouteHandler(string tag = "v1.11.0", byte[]? payload = null, bool sums = true, bool testDmg = false) : HttpMessageHandler
    {
        private readonly string _macArm64Asset = testDmg ? MacArm64Asset.Replace(".dmg", "-test.dmg") : MacArm64Asset;
        private readonly string _macX64Asset = testDmg ? MacX64Asset.Replace(".dmg", "-test.dmg") : MacX64Asset;

        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            var url = request.RequestUri!.AbsoluteUri;
            HttpResponseMessage response;
            if (url.Contains("releases/latest"))
            {
                var assets = $$"""
                    [{"name":"{{WindowsAsset}}","browser_download_url":"https://example/setup.exe","size":{{Payload.Length}}},
                     {"name":"{{_macArm64Asset}}","browser_download_url":"https://example/mac-arm64.dmg","size":{{Payload.Length}}},
                     {"name":"{{_macX64Asset}}","browser_download_url":"https://example/mac-x64.dmg","size":{{Payload.Length}}},
                     {"name":"{{LinuxArm64Asset}}","browser_download_url":"https://example/linux-arm64.deb","size":{{Payload.Length}}},
                     {"name":"{{LinuxX64Asset}}","browser_download_url":"https://example/linux-x64.deb","size":{{Payload.Length}}}
                     {{(sums ? ",{\"name\":\"SHA256SUMS.txt\",\"browser_download_url\":\"https://example/sums.txt\",\"size\":100}" : "")}}]
                    """;
                response = Json($$"""{"tag_name":"{{tag}}","assets":{{assets}}}""");
            }
            else if (url.Contains("sums.txt"))
            {
                response = Text($"{PayloadSha}  {WindowsAsset}\n{PayloadSha}  {_macArm64Asset}\n{PayloadSha}  {_macX64Asset}\n{PayloadSha}  {LinuxArm64Asset}\n{PayloadSha}  {LinuxX64Asset}\n");
            }
            else
            {
                response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload ?? Payload) };
            }
            return Task.FromResult(response);
        }

        private static HttpResponseMessage Json(string body) =>
            new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

        private static HttpResponseMessage Text(string body) =>
            new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/plain") };
    }
}