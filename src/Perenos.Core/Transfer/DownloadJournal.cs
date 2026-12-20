using System.Text.Json;
using System.Text.Json.Serialization;
using Perenos.Core.Devices;

namespace Perenos.Core.Transfer;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(List<PendingDownload>))]
internal sealed partial class DownloadJournalJsonContext : JsonSerializerContext;

/// <summary>An interrupted download that can be resumed after the app restarts.</summary>
public sealed record PendingDownload(
    long AppId,
    string BundleId,
    string Name,
    string Version,
    string? ExternalVersionId,
    string TargetPath,
    string? AccountKey = null)
{
    public InstalledApp ToInstalledApp() => new(BundleId, Name, Version, null, AppId, ExternalVersionId, null, null, null);
}

/// <summary>
/// Persists in-flight downloads next to the download folder so a restart can resume them
/// (ipatool continues a partial <c>.tmp</c> when re-run with the same target path).
/// </summary>
public static class DownloadJournal
{
    private static readonly Lock Gate = new();
    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static string JournalPath(string downloadDirectory) =>
        Path.Combine(downloadDirectory, ".perenos-downloads.json");

    public static List<PendingDownload> Load(string downloadDirectory)
    {
        TryLoad(downloadDirectory, out var entries);
        return entries;
    }

    internal static bool TryLoad(string downloadDirectory, out List<PendingDownload> entries)
    {
        var path = JournalPath(downloadDirectory);
        var readable = ReadFile(path, out entries);
        if (File.Exists(path + ".recovery"))
        {
            readable &= ReadFile(path + ".recovery", out var recovery);
            entries.AddRange(recovery);
        }
        // The user can resume readable entries. Automatic cleanup requires both files to be intact.
        return readable;
    }

    private static bool ReadFile(string path, out List<PendingDownload> entries)
    {
        entries = [];
        try
        {
            var data = JsonSerializer.Deserialize(File.ReadAllText(path), DownloadJournalJsonContext.Default.ListPendingDownload);
            if (data is null)
                return false;
            foreach (var entry in data)
            {
                if (entry is null || string.IsNullOrWhiteSpace(entry.TargetPath)
                    || entry.BundleId is null || entry.Name is null || entry.Version is null)
                    continue;
                entries.Add(entry);
            }
            return entries.Count == data.Count;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            AppLog.Warn("Could not read the interrupted downloads. Preserving the journal and staging files.");
            return false;
        }
    }

    public static void Record(string downloadDirectory, PendingDownload entry)
    {
        lock (Gate)
        {
            var path = JournalPath(downloadDirectory);
            if (!ReadFile(path, out var list))
            {
                // Keep the original, including partial or malformed entries, for recovery.
                path += ".recovery";
                if (!ReadFile(path, out list))
                    return;
            }
            list.RemoveAll(e => string.Equals(e.TargetPath, entry.TargetPath, PathComparison));
            list.Add(entry);
            Save(path, list);
        }
    }

    public static void Complete(string downloadDirectory, string targetPath)
    {
        lock (Gate)
        {
            var path = JournalPath(downloadDirectory);
            Remove(path);
            if (File.Exists(path + ".recovery"))
                Remove(path + ".recovery");
        }

        void Remove(string path)
        {
            if (ReadFile(path, out var list)
                && list.RemoveAll(e => string.Equals(e.TargetPath, targetPath, PathComparison)) > 0)
                Save(path, list);
        }
    }

    /// <summary>Journaled downloads with data still in staging.</summary>
    public static List<PendingDownload> Pending(string downloadDirectory) =>
        Load(downloadDirectory).Where(e => File.Exists(e.TargetPath) || File.Exists(e.TargetPath + ".tmp")).ToList();

    private static void Save(string path, List<PendingDownload> list)
    {
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(list, DownloadJournalJsonContext.Default.ListPendingDownload));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Debug($"Could not persist the download journal: {ex.Message}");
            try { File.Delete(temporary); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
        }
    }
}
