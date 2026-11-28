using System.Net;
using System.Security.Cryptography;
using System.Text;
using Perenos.Core;

namespace Perenos.Core.Tests;

public class AutoUpdateServiceTests
{
    private static readonly byte[] Payload = Encoding.UTF8.GetBytes("installer-payload");
    private static readonly string PayloadSha = Convert.ToHexString(SHA256.HashData(Payload)).ToLowerInvariant();

    [Fact]
    public async Task DownloadsVerifiesAndAppliesWhenIdle()
    {
        var applier = new RecordingApplier();
        var service = Create(applier, busy: false);

        var outcome = await service.RunOnceAsync();

        Assert.Equal(UpdateOutcome.RestartRequested, outcome);
        Assert.NotNull(applier.Applied);
        Assert.Equal(Payload, await File.ReadAllBytesAsync(applier.Applied!.Value.Path));
        Assert.Equal(PayloadSha, UpdateChecker.Sha256For(await File.ReadAllTextAsync(applier.Applied.Value.SumsPath), "Perenos-1.11.0-setup-x64.exe"));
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
        RecordingApplier applier,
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

    private sealed class RecordingApplier : IUpdateApplier
    {
        public (string Path, string SumsPath)? Applied { get; private set; }

        public Task<UpdateOutcome> ApplyAsync(ReleaseAsset asset, string stagedPath, CancellationToken cancellationToken = default)
        {
            Applied = (stagedPath, Path.Combine(Path.GetDirectoryName(stagedPath)!, "SHA256SUMS.txt"));
            return Task.FromResult(UpdateOutcome.RestartRequested);
        }
    }

    private sealed class RouteHandler(string tag = "v1.11.0", byte[]? payload = null, bool sums = true) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            var url = request.RequestUri!.AbsoluteUri;
            HttpResponseMessage response;
            if (url.Contains("releases/latest"))
            {
                var assets = $$"""
                    [{"name":"Perenos-1.11.0-setup-x64.exe","browser_download_url":"https://example/setup.exe","size":{{Payload.Length}}}
                    {{(sums ? ",{\"name\":\"SHA256SUMS.txt\",\"browser_download_url\":\"https://example/sums.txt\",\"size\":100}" : "")}}]
                    """;
                response = Json($$"""{"tag_name":"{{tag}}","assets":{{assets}}}""");
            }
            else if (url.Contains("sums.txt"))
            {
                response = Text($"{PayloadSha}  Perenos-1.11.0-setup-x64.exe\n");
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