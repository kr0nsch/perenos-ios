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
    public async Task<AppUpdateInfo?> CheckAppAsync(string currentVersion, CancellationToken cancellationToken = default)
    {
        var json = await GetJsonAsync("https://api.github.com/repos/kr0nsch/perenos-ios/releases/latest", cancellationToken).ConfigureAwait(false);
        var tag = json.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
        var url = json.TryGetProperty("html_url", out var u) ? u.GetString() : null;
        if (string.IsNullOrWhiteSpace(tag))
            return null;
        var latest = tag.TrimStart('v', 'V');
        return IsNewer(currentVersion, latest) ? new AppUpdateInfo("Perenos", latest, url ?? "") : null;
    }

    /// <summary>The newest release with its assets, or null when the current version is up to date.</summary>
    public async Task<AppRelease?> CheckAppReleaseAsync(string currentVersion, CancellationToken cancellationToken = default)
    {
        var json = await GetJsonAsync("https://api.github.com/repos/kr0nsch/perenos-ios/releases/latest", cancellationToken).ConfigureAwait(false);
        var tag = json.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
        if (string.IsNullOrWhiteSpace(tag))
            return null;
        var latest = tag.TrimStart('v', 'V');
        if (!IsNewer(currentVersion, latest))
            return null;
        var assets = new List<ReleaseAsset>();
        if (json.TryGetProperty("assets", out var array) && array.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in array.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() : null;
                var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
                    continue;
                assets.Add(new ReleaseAsset(name, url, asset.TryGetProperty("size", out var s) ? s.GetInt64() : 0));
            }
        }
        return new AppRelease(latest, assets);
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
        foreach (var line in sumsText.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && parts[^1].TrimStart('*') == assetName && parts[0].Length == 64)
                return parts[0];
        }
        return null;
    }

    /// <summary>Downloads a small text artifact (checksums) over HTTPS.</summary>
    public async Task<string> DownloadTextAsync(string url, CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync(url, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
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
    public static bool IsNewer(string current, string latest)
    {
        if (!Version.TryParse(Pad(current), out var c) || !Version.TryParse(Pad(latest), out var l))
            return false;
        return l > c;
    }

    private static string Pad(string version)
    {
        var parts = version.Trim().Split('.', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (parts.Count is < 2 or > 4)
            return version;
        while (parts.Count < 3)
            parts.Add("0");
        return string.Join('.', parts);
    }

    /// <summary>Streams <paramref name="url"/> to disk and keeps it only if its SHA-256 matches.</summary>
    public async Task DownloadVerifiedAsync(string url, string expectedSha256, string destination, CancellationToken cancellationToken = default)
    {
        var fullPath = Path.GetFullPath(destination);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var temp = fullPath + ".download";
        try
        {
            using (var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                using var target = File.Create(temp);
                using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[81920];
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    sha.AppendData(buffer, 0, read);
                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }
                var hash = Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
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
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("Perenos");
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        return document.RootElement.Clone();
    }
}