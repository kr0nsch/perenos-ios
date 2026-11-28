using Perenos.Core.Ipatool;

namespace Perenos.Core.Tests;

public class IpatoolOutputTests
{
    [Fact]
    public void ParsesSuccessEvent()
    {
        var output = new IpatoolOutput();
        Assert.True(output.TryAdd("""{"level":"info","name":"Anna","email":"anna@example.com","success":true,"time":"2026-10-26T19:35:56+03:00"}"""));

        Assert.True(output.Succeeded);
        Assert.Equal("anna@example.com", IpatoolOutput.GetString(output.SuccessEvent!.Value, "email"));
        Assert.Null(output.Error);
    }

    [Fact]
    public void ReadsLatestVersionId()
    {
        using var document = System.Text.Json.JsonDocument.Parse("""{"externalVersionIdentifiers":["814162087","816141148","887160241"]}""");

        Assert.Equal("887160241", IpatoolOutput.GetLatestVersionId(document.RootElement));
    }

    [Fact]
    public void ReadsAllVersionIdsOldestFirst()
    {
        using var document = System.Text.Json.JsonDocument.Parse("""{"externalVersionIdentifiers":["814162087","816141148","887160241"]}""");

        Assert.Equal(new[] { "814162087", "816141148", "887160241" }, IpatoolOutput.ReadVersionIds(document.RootElement));
    }

    [Fact]
    public void ReadsVersionIdsFromNumbers()
    {
        using var document = System.Text.Json.JsonDocument.Parse("""{"externalVersionIdentifiers":[814162087,887160241]}""");

        Assert.Equal(new[] { "814162087", "887160241" }, IpatoolOutput.ReadVersionIds(document.RootElement));
    }

    [Fact]
    public void ReturnsNullVersionIdsWhenAbsent()
    {
        using var document = System.Text.Json.JsonDocument.Parse("""{"success":true}""");

        Assert.Null(IpatoolOutput.ReadVersionIds(document.RootElement));
    }

    [Fact]
    public void ReadsVersionMetadata()
    {
        using var document = System.Text.Json.JsonDocument.Parse(
            """{"externalVersionID":"887160241","displayVersion":"12.1","releaseDate":"2026-11-19T00:00:00Z","minimumOSVersion":"15.0","success":true}""");

        var info = IpatoolOutput.ReadVersionMetadata(document.RootElement);
        Assert.NotNull(info);
        Assert.Equal("887160241", info!.ExternalVersionId);
        Assert.Equal("12.1", info.DisplayVersion);
        Assert.Equal("15.0", info.MinimumOsVersion);
        Assert.Equal(new DateTimeOffset(2026, 11, 19, 0, 0, 0, TimeSpan.Zero), info.ReleaseDate);
    }

    [Fact]
    public void ReadsVersionMetadataWithoutMinimumOs()
    {
        using var document = System.Text.Json.JsonDocument.Parse("""{"externalVersionID":"887160241","displayVersion":"12.1"}""");

        var info = IpatoolOutput.ReadVersionMetadata(document.RootElement);
        Assert.NotNull(info);
        Assert.Null(info!.MinimumOsVersion);
        Assert.Null(info.ReleaseDate);
    }

    [Fact]
    public void ReturnsNullVersionMetadataWhenNoId()
    {
        using var document = System.Text.Json.JsonDocument.Parse("""{"displayVersion":"12.1"}""");

        Assert.Null(IpatoolOutput.ReadVersionMetadata(document.RootElement));
    }

    [Fact]
    public void ParsesErrorEvent()
    {
        var output = new IpatoolOutput();
        output.TryAdd("""{"level":"error","error":"failed to get account: failed to get item: aes.KeyUnwrap(): integrity check failed.","success":false}""");

        Assert.False(output.Succeeded);
        Assert.StartsWith("failed to get account", output.Error);
        Assert.Equal(IpatoolErrorKind.NotSignedIn, IpatoolOutput.Classify(output.Error));
    }

    [Fact]
    public void ParsesErrorEventAfterProgressBarPrefix()
    {
        var output = new IpatoolOutput();
        var segment = """downloading   0% |                                                 | ( 0/ 1 B) {"level":"error","error":"failed to send redownload request: send Store commerce request: unexpected response from Apple (HTTP 403): empty or non-plist body","success":false}""";

        Assert.True(output.TryAdd(segment));
        Assert.False(output.Succeeded);
        Assert.Contains("HTTP 403", output.Error);
        Assert.Equal(IpatoolErrorKind.Network, IpatoolOutput.Classify(output.Error));
    }

    [Fact]
    public void CollectsMessagesForTwoFactorPrompt()
    {
        var output = new IpatoolOutput();
        output.TryAdd("""{"level":"info","message":"preparing authentication; the first login may take a few minutes"}""");
        output.TryAdd("""{"level":"info","message":"2FA code is required; run the command again and supply a code using the `--auth-code` flag"}""");

        Assert.Contains(output.Messages, m => m.Contains("2FA code is required"));
        Assert.False(output.Succeeded);
    }

    [Theory]
    [InlineData("downloading")]
    [InlineData("")]
    [InlineData("{not json")]
    [InlineData("[1,2,3]")]
    public void IgnoresNonEventSegments(string segment) => Assert.False(new IpatoolOutput().TryAdd(segment));

    [Theory]
    [InlineData("downloading  45% |█████     | (123/274 MB, 12 MB/s)", 0.45)]
    [InlineData("downloading 100% |██████████| (274/274 MB)", 1.0)]
    [InlineData("downloading   0% |          | (0 B/274 MB)", 0.0)]
    public void ReadsProgressBar(string segment, double expected) =>
        Assert.Equal(expected, IpatoolOutput.ParseProgressFraction(segment)!.Value, 3);

    [Theory]
    [InlineData("downloading (12 MB, 3 MB/s)")]
    [InlineData("version 2.7.0")]
    public void ProgressWithoutPercentIsUnknown(string segment) => Assert.Null(IpatoolOutput.ParseProgressFraction(segment));

    [Theory]
    [InlineData("license is required", IpatoolErrorKind.LicenseRequired)]
    [InlineData("failed to purchase item with param 'STDQ': purchasing paid apps is not supported", IpatoolErrorKind.PaidAppNotSupported)]
    [InlineData("password token is expired", IpatoolErrorKind.SessionExpired)]
    [InlineData("password token is expired: purchase history items request returned HTTP 401", IpatoolErrorKind.HistoryUnavailable)]
    [InlineData("failed to retrieve purchase history items: request failed: framework rejected response", IpatoolErrorKind.HistoryUnavailable)]
    [InlineData("received error: item is temporarily unavailable", IpatoolErrorKind.TemporarilyUnavailable)]
    [InlineData("app not found", IpatoolErrorKind.AppNotFound)]
    [InlineData("request failed: dial tcp: lookup p25-buy.itunes.apple.com: no such host", IpatoolErrorKind.Network)]
    [InlineData("failed to resolve latest iOS version for redownload: failed to resolve the country code: available storefronts request failed", IpatoolErrorKind.Network)]
    [InlineData("failed to send redownload request: send Store commerce request: unexpected response from Apple (HTTP 403): empty or non-plist body", IpatoolErrorKind.Network)]
    [InlineData("keychain passphrase is required when not running in interactive mode", IpatoolErrorKind.NotSignedIn)]
    [InlineData("save Apple authentication state: failed to set item: Keychain Error. (-60006)", IpatoolErrorKind.KeychainAccess)]
    [InlineData("failed to set item: User interaction is not allowed. (-25308)", IpatoolErrorKind.KeychainAccess)]
    [InlineData("Could not save to the login keychain (security exit 1): security: SecKeychainItemCreateFromContent: User interaction is not allowed.", IpatoolErrorKind.KeychainAccess)]
    [InlineData("subscription required", IpatoolErrorKind.SubscriptionRequired)]
    [InlineData("something unexpected", IpatoolErrorKind.Unknown)]
    [InlineData(null, IpatoolErrorKind.Unknown)]
    public void ClassifiesErrors(string? error, IpatoolErrorKind expected) => Assert.Equal(expected, IpatoolOutput.Classify(error));
}
