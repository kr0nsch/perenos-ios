using System.Net;
using System.Security.Cryptography;
using System.Text;
using Perenos.Core;

namespace Perenos.Core.Tests;

public class UpdateCheckerTests
{
    [Theory]
    [InlineData("1.9.0", "1.10.0", true)]
    [InlineData("1.9.0", "1.9.0", false)]
    [InlineData("1.9.0", "1.8.0", false)]
    [InlineData("1.9", "1.9.1", true)]
    [InlineData("1.9.0", "2.0", true)]
    [InlineData("bad", "1.0.0", false)]
    public void ComparesVersions(string current, string latest, bool expected) =>
        Assert.Equal(expected, UpdateChecker.IsNewer(current, latest));

    [Fact]
    public async Task DetectsNewerAppRelease()
    {
        var handler = new FakeHandler("""{"tag_name":"v1.10.0","html_url":"https://github.com/kr0nsch/perenos-ios/releases/tag/v1.10.0"}""");
        var checker = new UpdateChecker(new HttpClient(handler));

        var update = await checker.CheckAppAsync("1.9.0");

        Assert.NotNull(update);
        Assert.Equal("1.10.0", update!.Latest);
        Assert.Equal("Perenos", handler.UserAgent);
    }

    [Fact]
    public async Task NoUpdateWhenCurrentIsLatest()
    {
        var checker = new UpdateChecker(new HttpClient(new FakeHandler("""{"tag_name":"v1.9.0"}""")));

        Assert.Null(await checker.CheckAppAsync("1.9.0"));
    }

    [Fact]
    public async Task DetectsNewerIpatoolCommit()
    {
        var checker = new UpdateChecker(new HttpClient(new FakeHandler("""{"sha":"abcdef1234567890"}""")));

        var update = await checker.CheckIpatoolAsync("3b02b4c");

        Assert.NotNull(update);
        Assert.Equal("abcdef1", update!.Latest);
    }

    [Fact]
    public async Task NoIpatoolUpdateWhenCommitMatches()
    {
        var checker = new UpdateChecker(new HttpClient(new FakeHandler("""{"sha":"3b02b4c55576562f"}""")));

        Assert.Null(await checker.CheckIpatoolAsync("3b02b4c"));
    }

    [Fact]
    public async Task DownloadVerifiedRejectsBadChecksum()
    {
        var checker = new UpdateChecker(new HttpClient(new FakeHandler("payload", "text/plain")));
        var path = Path.Combine(Path.GetTempPath(), $"perenos-update-{Guid.NewGuid():N}.bin");

        await Assert.ThrowsAsync<InvalidDataException>(() => checker.DownloadVerifiedAsync("https://example/x", new string('0', 64), path));

        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task DownloadVerifiedWritesMatchingFile()
    {
        var bytes = Encoding.UTF8.GetBytes("payload");
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var checker = new UpdateChecker(new HttpClient(new FakeHandler("payload", "text/plain")));
        var path = Path.Combine(Path.GetTempPath(), $"perenos-update-{Guid.NewGuid():N}.bin");
        try
        {
            await checker.DownloadVerifiedAsync("https://example/x", sha, path);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SelectsPackageForPlatformAndInstallKind()
    {
        var release = new AppRelease("1.11.0",
        [
            new ReleaseAsset("Perenos-1.11.0-setup-x64.exe", "https://example/setup", 1),
            new ReleaseAsset("Perenos-1.11.0-portable-x64.zip", "https://example/portable", 2),
            new ReleaseAsset("Perenos-1.11.0-macos-arm64-preview.dmg", "https://example/preview", 3),
            new ReleaseAsset("Perenos-1.11.0-macos-arm64-test.dmg", "https://example/dmg", 3),
            new ReleaseAsset("SHA256SUMS.txt", "https://example/sums", 4),
        ]);

        Assert.Equal("Perenos-1.11.0-setup-x64.exe", UpdateChecker.SelectAsset(release, true, false, "X64")!.Name);
        Assert.Equal("Perenos-1.11.0-portable-x64.zip", UpdateChecker.SelectAsset(release, true, true, "X64")!.Name);
        Assert.Equal("Perenos-1.11.0-macos-arm64-test.dmg", UpdateChecker.SelectAsset(release, false, false, "Arm64")!.Name);
        Assert.Null(UpdateChecker.SelectAsset(release, false, false, "X64"));

        var withStable = new AppRelease("1.11.0",
        [
            new ReleaseAsset("Perenos-1.11.0-macos-arm64-test.dmg", "https://example/test", 1),
            new ReleaseAsset("Perenos-1.11.0-macos-arm64.dmg", "https://example/stable", 2),
        ]);
        Assert.Equal("Perenos-1.11.0-macos-arm64.dmg", UpdateChecker.SelectAsset(withStable, false, false, "Arm64")!.Name);

        var withLinux = new AppRelease("1.12.0",
        [
            new ReleaseAsset("Perenos-1.12.0-linux-x64.deb", "https://example/deb", 1),
            new ReleaseAsset("Perenos-1.12.0-linux-x64.tar.gz", "https://example/tar", 2),
            new ReleaseAsset("Perenos-1.12.0-linux-arm64.tar.gz", "https://example/arm-tar", 3),
        ]);
        Assert.Equal("Perenos-1.12.0-linux-x64.deb", UpdateChecker.SelectAsset(withLinux, System.Runtime.InteropServices.OSPlatform.Linux, false, "X64")!.Name);
        Assert.Equal("Perenos-1.12.0-linux-x64.tar.gz", UpdateChecker.SelectAsset(withLinux, System.Runtime.InteropServices.OSPlatform.Linux, true, "X64")!.Name);
        Assert.Equal("Perenos-1.12.0-linux-arm64.tar.gz", UpdateChecker.SelectAsset(withLinux, System.Runtime.InteropServices.OSPlatform.Linux, false, "Arm64")!.Name);
    }

    [Fact]
    public void ParsesChecksumsForNamedAsset()
    {
        var hashA = new string('a', 64);
        var hashB = new string('b', 64);
        var sums = $"{hashA}  Perenos-1.11.0-setup-x64.exe\n{hashB} *Perenos-1.11.0-portable-x64.zip\n";
        Assert.Equal(hashA, UpdateChecker.Sha256For(sums, "Perenos-1.11.0-setup-x64.exe"));
        Assert.Equal(hashB, UpdateChecker.Sha256For(sums, "Perenos-1.11.0-portable-x64.zip"));
        Assert.Null(UpdateChecker.Sha256For(sums, "missing.exe"));
        Assert.Null(UpdateChecker.Sha256For("short  Perenos-1.11.0-setup-x64.exe\n", "Perenos-1.11.0-setup-x64.exe"));
    }

    private sealed class FakeHandler(string body, string contentType = "application/json") : HttpMessageHandler
    {
        public string? UserAgent { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            UserAgent = request.Headers.UserAgent.ToString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, contentType),
            });
        }
    }
}