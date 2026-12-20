using System.IO.Compression;
using Netimobiledevice.Plist;

namespace Perenos.Core.Devices;

/// <summary>The parts of an IPA that installation needs: identity, requirements and App Store metadata.</summary>
public sealed record IpaPackage(
    string BundleId,
    string Version,
    string? MinimumOsVersion,
    byte[]? ITunesMetadata,
    byte[]? Sinf,
    long? AppStoreId = null,
    string? ExternalVersionId = null)
{
    private const long MaxMetadataBytes = 8 * 1024 * 1024;

    public static IpaPackage Read(string path)
    {
        using var zip = ZipFile.OpenRead(path);

        var infoPlist = FindMainInfo(zip);
        var sinf = FindLicense(zip, infoPlist);
        var info = PropertyList.LoadFromByteArray(ReadEntry(infoPlist)).AsDictionaryNode();
        var bundleId = GetString(info, "CFBundleIdentifier") ?? throw new InvalidDataException("The app has no bundle identifier.");

        var metadataEntry = zip.GetEntry("iTunesMetadata.plist");
        var bytes = metadataEntry is null ? null : ReadEntry(metadataEntry);
        var metadata = bytes is null ? null : PropertyList.LoadFromByteArray(bytes) as DictionaryNode;
        var version = GetString(info, "CFBundleShortVersionString") ?? GetString(metadata, "bundleShortVersionString")
            ?? GetString(info, "CFBundleVersion") ?? "";
        var externalVersion = GetLong(metadata, "softwareVersionExternalIdentifier");
        return new IpaPackage(
            bundleId,
            version,
            GetString(info, "MinimumOSVersion"),
            bytes,
            sinf is null ? null : ReadEntry(sinf),
            GetLong(metadata, "itemId"),
            externalVersion is > 0 ? externalVersion.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : null);
    }

    // Scan and install must agree on one main app, even with embedded watch apps and frameworks.
    internal static ZipArchiveEntry FindMainInfo(ZipArchive zip)
    {
        ZipArchiveEntry? main = null;
        foreach (var entry in zip.Entries)
        {
            if (entry.Name != "Info.plist" || !entry.FullName.StartsWith("Payload/", StringComparison.Ordinal))
                continue;
            var parts = entry.FullName.Split('/');
            if (parts.Length != 3 || !parts[1].EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                continue;
            if (main is not null)
                throw new InvalidDataException("The IPA contains multiple main apps.");
            main = entry;
        }
        return main ?? throw new InvalidDataException("The IPA does not contain an app.");
    }

    internal static ZipArchiveEntry? FindLicense(ZipArchive zip, ZipArchiveEntry info)
    {
        var prefix = info.FullName[..^"Info.plist".Length] + "SC_Info/";
        return zip.Entries.FirstOrDefault(e => e.FullName.StartsWith(prefix, StringComparison.Ordinal)
            && e.FullName.IndexOf('/', prefix.Length) < 0 && e.Name.EndsWith(".sinf", StringComparison.OrdinalIgnoreCase)
            && e.Length is > 0 and <= MaxMetadataBytes);
    }

    internal static byte[] ReadEntry(ZipArchiveEntry entry, long limit = MaxMetadataBytes)
    {
        if (entry.Length > limit)
            throw new InvalidDataException($"{entry.FullName} is unexpectedly large.");
        using var stream = entry.Open();
        var bytes = new byte[checked((int)entry.Length)];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static string? GetString(DictionaryNode? dict, string key) =>
        dict is not null && dict.TryGetValue(key, out var node) && node is StringNode s ? s.Value : null;

    private static long? GetLong(DictionaryNode? dict, string key) =>
        dict is not null && dict.TryGetValue(key, out var node) ? node switch
        {
            IntegerNode i => i.SignedValue,
            StringNode s when long.TryParse(s.Value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var value) => value,
            _ => null,
        } : null;
}
