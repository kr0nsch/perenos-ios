using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Perenos.Core;

/// <summary>
/// Expand the verified package on the destination volume while the app is still running.
/// The detached helper only renames directories. The previous installation retains Data
/// until the new binaries are in place, and a failed swap never deletes the backup.
/// </summary>
internal sealed class PortableUpdate
{
    private PortableUpdate(string app, string work)
    {
        App = app;
        Work = work;
    }

    internal string App { get; }
    internal string Work { get; }
    internal string Next => Path.Combine(Work, "Perenos");
    internal string Previous => Path.Combine(Work, "previous");

    internal static async Task<PortableUpdate> PrepareAsync(string appDirectory, string archive, bool windows, CancellationToken token)
    {
        var app = new DirectoryInfo(appDirectory);
        if (app.Parent is null || app.LinkTarget is not null || !File.Exists(Path.Combine(app.FullName, AppPaths.PortableMarkerFileName)))
            throw new InvalidDataException("A portable update needs a dedicated application folder.");
        var work = Path.Combine(app.Parent.FullName, $".perenos-update-{Guid.NewGuid():N}");
        var update = new PortableUpdate(Path.TrimEndingDirectorySeparator(app.FullName), work);
        Directory.CreateDirectory(work);
        try
        {
            if (windows)
                await ZipFile.ExtractToDirectoryAsync(archive, work, token).ConfigureAwait(false);
            else
            {
                await using var file = File.OpenRead(archive);
                await using var gzip = new GZipStream(file, CompressionMode.Decompress);
                await TarFile.ExtractToDirectoryAsync(gzip, work, overwriteFiles: false, token).ConfigureAwait(false);
            }

            var executable = Path.Combine(update.Next, windows ? "Perenos.exe" : "Perenos");
            var engine = Path.Combine(update.Next, "tools", windows ? "ipatool.exe" : "ipatool");
            if (!File.Exists(executable) || !File.Exists(engine)
                || !File.Exists(Path.Combine(update.Next, AppPaths.PortableMarkerFileName))
                || Directory.EnumerateFileSystemEntries(work).Count() != 1
                || ContainsLink(new DirectoryInfo(update.Next))
                || Directory.EnumerateFileSystemEntries(update.Next).Any(path =>
                    string.Equals(Path.GetFileName(path), "Data", StringComparison.OrdinalIgnoreCase))
                || Path.Exists(update.Previous))
                throw new InvalidDataException("The update is not a complete portable package.");

            if (!OperatingSystem.IsWindows() && !windows
                && (!File.GetUnixFileMode(executable).HasFlag(UnixFileMode.UserExecute)
                    || !File.GetUnixFileMode(engine).HasFlag(UnixFileMode.UserExecute)))
                throw new InvalidDataException("The portable package is missing executable permissions.");
            return update;
        }
        catch
        {
            update.DiscardPreparation();
            throw;
        }
    }

    // Only call before launching the helper. Once it starts, Work may hold a user's original files.
    internal void DiscardPreparation()
    {
        try
        {
            Directory.Delete(Work, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Debug("Could not remove the unpacked update.");
        }
    }

    internal void Configure(ProcessStartInfo start)
    {
        // Paths are data, never script fragments. This also handles Unicode and shell metacharacters.
        start.Environment["PERENOS_APP"] = App;
        start.Environment["PERENOS_NEXT"] = Next;
        start.Environment["PERENOS_PREVIOUS"] = Previous;
        start.Environment["PERENOS_WORK"] = Work;
    }

    // Swapping a shared folder would relocate a custom library and invalidate saved paths.
    // In that case the user gets the verified archive for manual installation.
    internal bool NeedsManualInstall => HasExtraFiles(App, Next, root: true);

    private static bool ContainsLink(DirectoryInfo directory)
    {
        if (directory.Attributes.HasFlag(FileAttributes.ReparsePoint))
            return true;
        foreach (var item in directory.EnumerateFileSystemInfos())
        {
            if (item.Attributes.HasFlag(FileAttributes.ReparsePoint) || (item is DirectoryInfo sub && ContainsLink(sub)))
                return true;
        }
        return false;
    }

    private static bool HasExtraFiles(string current, string replacement, bool root = false)
    {
        foreach (var item in new DirectoryInfo(current).EnumerateFileSystemInfos())
        {
            if (item.Attributes.HasFlag(FileAttributes.ReparsePoint))
                return true;
            if (root && item is DirectoryInfo &&
                item.Name.Equals("Data", OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                continue;
            var other = Path.Combine(replacement, item.Name);
            if (item is DirectoryInfo)
            {
                if (!Directory.Exists(other) || HasExtraFiles(item.FullName, other))
                    return true;
            }
            else if (!File.Exists(other) && !(root && item is FileInfo file && IsRuntimeDuplicate(file, replacement)))
                return true;
        }
        return false;
    }

    // Windows runtime packs ship the DAC twice. The second filename includes the
    // patch build number and changes on servicing. Never trust the filename alone.
    private static bool IsRuntimeDuplicate(FileInfo file, string replacement)
    {
        const string common = "mscordaccore.dll";
        const string x64 = "mscordaccore_amd64_amd64_";
        const string arm64 = "mscordaccore_arm64_arm64_";
        var name = file.Name;
        if (!(name.StartsWith(x64, StringComparison.Ordinal) || name.StartsWith(arm64, StringComparison.Ordinal))
            || !name.EndsWith(".dll", StringComparison.Ordinal)
            || !Version.TryParse(name.AsSpan(x64.Length, name.Length - x64.Length - 4), out var version)
            || version.Revision < 0 || !File.Exists(Path.Combine(replacement, common)))
            return false;

        var sibling = new FileInfo(Path.Combine(file.DirectoryName!, common));
        if (!sibling.Exists || sibling.Attributes.HasFlag(FileAttributes.ReparsePoint)
            || file.Length is <= 0 or > 16 * 1024 * 1024 || sibling.Length != file.Length)
            return false;
        using var first = file.OpenRead();
        using var second = sibling.OpenRead();
        return SHA256.HashData(first).AsSpan().SequenceEqual(SHA256.HashData(second));
    }
}
