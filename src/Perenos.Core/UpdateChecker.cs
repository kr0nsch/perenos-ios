using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace Perenos.Core;

/// <summary>An available update for the app or the bundled ipatool engine.</summary>
public sealed record AppUpdateInfo(string Component, string Latest, string Url);

/// <summary>A downloadable file of a GitHub release.</summary>
public sealed record ReleaseAsset(string Name, string Url, long Size);

/// <summary>A newer Perenos release with its downloadable packages.</summary>
public sealed record AppRelease(string Version, IReadOnlyList<ReleaseAsset> Assets);

/// <summary>
/// Checks GitHub for a newer Perenos release or ipatool commit, and downloads artifacts
/// only after verifying their SHA-256 against the release checksums.
/// </summary>
public sealed class UpdateChecker(HttpClient http)
{
    private const string ReleaseApi = "https://api.github.com/repos/kr0nsch/perenos-ios/releases/latest";
    private const string Releases = "https://github.com/kr0nsch/perenos-ios/releases";
    private const int MaxMetadataBytes = 1024 * 1024;
    private const long MaxPackageBytes = 1024L * 1024 * 1024;

    public async Task<AppUpdateInfo?> CheckAppAsync(string currentVersion, CancellationToken cancellationToken = default)
    {
        var json = await GetJsonAsync(ReleaseApi, cancellationToken).ConfigureAwait(false);
        var (tag, latest) = ReadTag(json);
        return IsNewer(currentVersion, latest) ? new AppUpdateInfo("Perenos", latest, $"{Releases}/tag/{tag}") : null;
    }

    /// <summary>The newest release with its assets, or null when the current version is up to date.</summary>
    public async Task<AppRelease?> CheckAppReleaseAsync(string currentVersion, CancellationToken cancellationToken = default)
    {
        var json = await GetJsonAsync(ReleaseApi, cancellationToken).ConfigureAwait(false);
        var (tag, latest) = ReadTag(json);
        if (!IsNewer(currentVersion, latest))
            return null;
        var assets = new List<ReleaseAsset>();
        if (json.TryGetProperty("assets", out var array) && array.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in array.EnumerateArray())
            {
                if (asset.ValueKind != JsonValueKind.Object
                    || !asset.TryGetProperty("name", out var n) || n.ValueKind != JsonValueKind.String
                    || !asset.TryGetProperty("browser_download_url", out var u) || u.ValueKind != JsonValueKind.String)
                    continue;
                var name = n.GetString()!;
                var url = u.GetString()!;
                if (string.IsNullOrWhiteSpace(name) || url != $"{Releases}/download/{tag}/{Uri.EscapeDataString(name)}")
                    continue;
                var size = asset.TryGetProperty("size", out var s) && s.ValueKind == JsonValueKind.Number &&
                    s.TryGetInt64(out var bytes) ? bytes : 0;
                assets.Add(new ReleaseAsset(name, url, size));
            }
        }
        return new AppRelease(latest, assets);
    }

    private static (string Tag, string Version) ReadTag(JsonElement json)
    {
        if (json.ValueKind != JsonValueKind.Object || !json.TryGetProperty("tag_name", out var property)
            || property.ValueKind != JsonValueKind.String || property.GetString() is not { Length: > 0 } tag)
            throw new InvalidDataException("Missing release tag.");
        var version = tag[0] is 'v' or 'V' ? tag[1..] : tag;
        if (ParseVersion(version) is null)
            throw new InvalidDataException("Unsupported release tag.");
        return (tag, version);
    }

    /// <summary>Picks the package for this platform and install kind; null when the release has none.</summary>
    public static ReleaseAsset? SelectAsset(AppRelease release, bool windows, bool portable, string architecture) =>
        SelectAsset(release, windows ? OSPlatform.Windows : OSPlatform.OSX, portable, architecture);

    /// <summary>Picks the package for this operating system and install kind; null when the release has none.</summary>
    public static ReleaseAsset? SelectAsset(AppRelease release, OSPlatform platform, bool portable, string architecture)
    {
        var arch = architecture.Equals("Arm64", StringComparison.OrdinalIgnoreCase) ? "arm64" : "x64";
        if (platform == OSPlatform.Windows)
        {
            var suffix = portable ? $"portable-{arch}.zip" : $"setup-{arch}.exe";
            return release.Assets.FirstOrDefault(a => a.Name == $"Perenos-{release.Version}-{suffix}")
                ?? release.Assets.FirstOrDefault(a => a.Name == $"Perenos-{release.Version}-{(portable ? "portable-x64.zip" : "setup-x64.exe")}");
        }
        if (platform == OSPlatform.Linux)
        {
            var tarGz = $"Perenos-{release.Version}-linux-{arch}.tar.gz";
            var deb = $"Perenos-{release.Version}-linux-{arch}.deb";
            if (portable)
                return release.Assets.FirstOrDefault(a => a.Name.Equals(tarGz, StringComparison.OrdinalIgnoreCase));
            return release.Assets.FirstOrDefault(a => a.Name.Equals(deb, StringComparison.OrdinalIgnoreCase))
                ?? release.Assets.FirstOrDefault(a => a.Name.Equals(tarGz, StringComparison.OrdinalIgnoreCase));
        }
        var macPrefix = $"Perenos-{release.Version}-macos-{arch}";
        return release.Assets.FirstOrDefault(a => a.Name.Equals($"{macPrefix}.dmg", StringComparison.OrdinalIgnoreCase))
            ?? release.Assets.FirstOrDefault(a => a.Name.Equals($"{macPrefix}-test.dmg", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The SHA-256 recorded for <paramref name="assetName"/> in a SHA256SUMS.txt body.</summary>
    public static string? Sha256For(string sumsText, string assetName)
    {
        string? match = null;
        foreach (var line in sumsText.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || (parts[^1] != assetName && parts[^1] != "*" + assetName))
                continue;
            if (match is not null || parts.Length != 2 || parts[0].Length != 64 || !parts[0].All(char.IsAsciiHexDigit))
                return null;
            match = parts[0];
        }
        return match;
    }

    /// <summary>Downloads a small text artifact (checksums) over HTTPS.</summary>
    public async Task<string> DownloadTextAsync(string url, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("Perenos");
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(MaxMetadataBytes, cancellationToken).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<AppUpdateInfo?> CheckIpatoolAsync(string currentCommit, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(currentCommit))
            return null;
        var json = await GetJsonAsync("https://api.github.com/repos/majd/ipatool/commits/main", cancellationToken).ConfigureAwait(false);
        var sha = json.TryGetProperty("sha", out var s) ? s.GetString() : null;
        if (string.IsNullOrWhiteSpace(sha) || sha.StartsWith(currentCommit, StringComparison.OrdinalIgnoreCase))
            return null;
        return new AppUpdateInfo("ipatool", sha[..Math.Min(7, sha.Length)], $"https://github.com/majd/ipatool/commit/{sha}");
    }

    /// <summary>True when <paramref name="latest"/> is a strictly newer semantic version.</summary>
    public static bool IsNewer(string current, string latest) =>
        ParseVersion(current.Trim()) is { } installed && ParseVersion(latest.Trim()) is { } available && available > installed;

    private static Version? ParseVersion(string version)
    {
        if (!version.All(c => char.IsAsciiDigit(c) || c == '.') || !Version.TryParse(version, out var value))
            return null;
        return new Version(value.Major, value.Minor, Math.Max(0, value.Build), Math.Max(0, value.Revision));
    }

    /// <summary>Streams a bounded release asset to disk and accepts it only after verification.</summary>
    public async Task DownloadVerifiedAsync(string url, string expectedSha256, string destination,
        CancellationToken cancellationToken = default, long expectedSize = 0)
    {
        if (expectedSize < 0 || expectedSize > MaxPackageBytes)
            throw new InvalidDataException("Invalid update package size.");
        var fullPath = Path.GetFullPath(destination);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var temp = $"{fullPath}.{Guid.NewGuid():N}.download";
        try
        {
            using (var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength is long length &&
                    (length > MaxPackageBytes || (expectedSize > 0 && length != expectedSize)))
                    throw new InvalidDataException("Unexpected update package size.");
                using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                using var target = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    total += read;
                    if (total > (expectedSize > 0 ? expectedSize : MaxPackageBytes))
                        throw new InvalidDataException("The update package is too large.");
                    sha.AppendData(buffer, 0, read);
                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }
                if (total == 0 || (expectedSize > 0 && total != expectedSize))
                    throw new InvalidDataException("Incomplete update package.");
                var hash = Convert.ToHexString(sha.GetHashAndReset());
                if (!string.Equals(hash, expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The downloaded file failed its SHA-256 check.");
            }
            File.Move(temp, fullPath, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private async Task<JsonElement> GetJsonAsync(string url, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(await DownloadTextAsync(url, cancellationToken).ConfigureAwait(false));
        return document.RootElement.Clone();
    }
}
