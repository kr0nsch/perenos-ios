using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace Perenos.Core.Catalog;

public sealed record RussianServiceApp(
    long AppId,
    string BundleId,
    string Name,
    string Family,
    string? Alias,
    string Category,
    string? Developer,
    string? ExternalVersionId = null,
    bool ListedInRussia = false,
    string? Version = null,
    string? MinimumOsVersion = null,
    long? SizeBytes = null);

/// <summary>Reads the published catalog and keeps a local copy for offline restoration.</summary>
public sealed class RussianServiceCatalog(string cachePath)
{
    private const string CatalogUrl = "https://kr0nsch.github.io/perenos-ios/catalog/russian-app-catalog.json";
    private const int MaxCatalogBytes = 8 * 1024 * 1024;
    private const int MaxAppCount = 5000;
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromDays(1);
    private static readonly HttpClient SharedHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(5),
        MaxResponseContentBufferSize = MaxCatalogBytes,
    };
    private static readonly Lazy<Snapshot> Bundled = new(LoadBundled);

    private readonly SemaphoreSlim _refreshGate = new(1);
    private readonly HttpClient _http = SharedHttp;
    private Snapshot? _current;
    private DateTime _refreshAfter;

    internal RussianServiceCatalog(string cachePath, HttpClient http) : this(cachePath) => _http = http;

    public static IReadOnlyList<RussianServiceApp> LoadDefault() => Bundled.Value.Apps;

    public async Task<IReadOnlyList<RussianServiceApp>> GetAppsAsync(CancellationToken cancellationToken = default)
    {
        await _refreshGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _current ??= LoadCached();
            if (DateTime.UtcNow < _refreshAfter)
                return _current.Apps;

            try
            {
                var json = await _http.GetByteArrayAsync(CatalogUrl, cancellationToken).ConfigureAwait(false);
                using var stream = new MemoryStream(json, writable: false);
                var published = Parse(stream);
                cancellationToken.ThrowIfCancellationRequested();
                if (published.LastChecked >= _current.LastChecked)
                {
                    _current = published;
                    SaveCached(json);
                }
                _refreshAfter = DateTime.UtcNow + RefreshInterval;
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or InvalidDataException or OperationCanceledException)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _refreshAfter = DateTime.UtcNow.AddMinutes(15);
                AppLog.Warn("Could not refresh the App Store candidate catalog. Using the local catalog.", ex);
            }
            return _current.Apps;
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    private Snapshot LoadCached()
    {
        try
        {
            using var stream = File.OpenRead(cachePath);
            var cached = Parse(stream);
            if (cached.LastChecked >= Bundled.Value.LastChecked)
            {
                var lastWrite = File.GetLastWriteTimeUtc(cachePath);
                if (lastWrite <= DateTime.UtcNow)
                    _refreshAfter = lastWrite + RefreshInterval;
                return cached;
            }
        }
        catch (FileNotFoundException)
        {
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            AppLog.Warn("Could not read the cached App Store candidate catalog.", ex);
        }
        return Bundled.Value;
    }

    private void SaveCached(byte[] json)
    {
        var temporaryPath = $"{cachePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporaryPath, json);
            File.Move(temporaryPath, cachePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("Could not save the App Store candidate catalog to disk.", ex);
            try { File.Delete(temporaryPath); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
        }
    }

    private static Snapshot LoadBundled()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Perenos.Core.Catalog.russian-app-catalog.json")
            ?? throw new InvalidDataException("The Russian service catalog is missing.");
        return Parse(stream);
    }

    private static Snapshot Parse(Stream stream)
    {
        if (stream.Length > MaxCatalogBytes)
            throw new InvalidDataException("The App Store candidate catalog is too large.");
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("schemaVersion", out var schema)
            || schema.ValueKind != JsonValueKind.Number || !schema.TryGetInt32(out var version) || version != 1
            || !DateOnly.TryParseExact(GetString(root, "lastChecked"), "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var lastChecked)
            || !root.TryGetProperty("apps", out var apps) || apps.ValueKind != JsonValueKind.Array
            || apps.GetArrayLength() is 0 or > MaxAppCount)
            throw new InvalidDataException("The App Store candidate catalog has an unsupported format.");

        var result = new List<RussianServiceApp>(apps.GetArrayLength());
        var ids = new HashSet<long>();
        foreach (var item in apps.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || !item.TryGetProperty("appId", out var id) || id.ValueKind != JsonValueKind.Number
                || !id.TryGetInt64(out var appId) || appId <= 0 || !ids.Add(appId)
                || GetString(item, "name") is not { Length: > 0 } name
                || GetString(item, "family") is not { Length: > 0 } family
                || !item.TryGetProperty("storefronts", out var storefronts) || storefronts.ValueKind != JsonValueKind.Object
                || !storefronts.TryGetProperty("ru", out var ru) || ru.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidDataException("The App Store candidate catalog contains an invalid entry.");

            result.Add(new RussianServiceApp(
                appId,
                GetString(item, "bundleId") ?? "",
                name,
                family,
                GetString(item, "alias"),
                GetString(item, "category") ?? "other",
                GetString(item, "developer"),
                GetString(item, "externalVersionId"),
                ru.GetBoolean(),
                GetString(item, "version"),
                GetString(item, "minimumOSVersion"),
                item.TryGetProperty("sizeBytes", out var size) && size.ValueKind == JsonValueKind.Number
                    && size.TryGetInt64(out var bytes) && bytes > 0 ? bytes : null));
        }
        return new Snapshot(lastChecked, result.AsReadOnly());
    }

    private static string? GetString(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private sealed record Snapshot(DateOnly LastChecked, IReadOnlyList<RussianServiceApp> Apps);
}
