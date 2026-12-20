using System.Runtime.InteropServices;

namespace Perenos.Core;

/// <summary>
/// Resolves platform-specific application data, with a portable Data folder override.
/// </summary>
public sealed class AppPaths
{
    public const string PortableMarkerFileName = "portable.txt";
    public const string ProductFolderName = "Perenos";
    public const string LegacyProductFolderName = "AppBridge";

    // Both the single-instance lock and the application services must see the same,
    // private directory. Never reuse another launch's demo data after PID recycling.
    private static readonly Lazy<string> DemoDirectory = new(() =>
        Directory.CreateTempSubdirectory($"PerenosDemo-{Environment.ProcessId}-").FullName);

    private readonly string? _legacyDataDirectory;
    private readonly string? _legacyDefaultDownloadDirectory;
    private readonly List<string> _migrationWarnings = [];

    internal AppPaths(
        string appDirectory,
        bool isPortable,
        string dataDirectory,
        string defaultDownloadDirectory,
        string? legacyDataDirectory = null,
        string? legacyDefaultDownloadDirectory = null)
    {
        AppDirectory = appDirectory;
        IsPortable = isPortable;
        DataDirectory = dataDirectory;
        DefaultDownloadDirectory = defaultDownloadDirectory;
        _legacyDataDirectory = legacyDataDirectory;
        _legacyDefaultDownloadDirectory = legacyDefaultDownloadDirectory;
    }

    public string AppDirectory { get; }

    public bool IsPortable { get; }

    public bool IsDemo { get; private init; }

    public string DataDirectory { get; }

    public string DefaultDownloadDirectory { get; }

    public string LogsDirectory => Path.Combine(DataDirectory, "Logs");

    public string IconsDirectory => Path.Combine(DataDirectory, "Icons");

    public string IpatoolHome => Path.Combine(DataDirectory, "ipatool");

    /// <summary>Private ipatool home for a secondary Apple Account, isolated from the primary one.</summary>
    public string AccountHome(string email)
    {
        var safe = string.Concat(email.Trim().Select(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or '@' ? c : '_'));
        return Path.Combine(DataDirectory, "accounts", safe.Trim('.').Length > 0 ? safe : "account");
    }

    public string PairRecordsDirectory => Path.Combine(DataDirectory, "PairRecords");

    public string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    public string IpatoolExecutable => Path.Combine(AppDirectory, "tools", OperatingSystem.IsWindows() ? "ipatool.exe" : "ipatool");

    public IReadOnlyList<string> MigrationWarnings => _migrationWarnings;

    public static AppPaths Detect(string? appDirectory = null)
    {
        appDirectory ??= AppContext.BaseDirectory;
        appDirectory = Path.GetFullPath(appDirectory);

        if (Environment.GetEnvironmentVariable("PERENOS_DEMO") == "1"
            || Environment.GetEnvironmentVariable("APPBRIDGE_DEMO") == "1"
            || Environment.GetCommandLineArgs().Any(arg =>
                arg.Equals("--demo", StringComparison.OrdinalIgnoreCase)
                || arg.Equals("--demo-saved", StringComparison.OrdinalIgnoreCase)))
        {
            var demoData = DemoDirectory.Value;
            return new AppPaths(appDirectory, true, demoData, Path.Combine(demoData, "Downloads")) { IsDemo = true };
        }

        if (File.Exists(Path.Combine(appDirectory, PortableMarkerFileName)))
        {
            var data = Path.Combine(appDirectory, "Data");
            return new AppPaths(appDirectory, true, data, Path.Combine(data, "Downloads"));
        }

        var localAppData = OperatingSystem.IsMacOS()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support")
            : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var downloads = GetDownloadsFolder();
        return new AppPaths(
            appDirectory,
            false,
            Path.Combine(localAppData, ProductFolderName),
            Path.Combine(downloads, ProductFolderName),
            Path.Combine(localAppData, LegacyProductFolderName),
            Path.Combine(downloads, LegacyProductFolderName));
    }

    public void EnsureCreated()
    {
        Migrate(_legacyDataDirectory, DataDirectory);
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(IpatoolHome);
        Directory.CreateDirectory(PairRecordsDirectory);
    }

    public void MigrateLegacyDownloadDirectory(SettingsStore settings)
    {
        if (_legacyDefaultDownloadDirectory is null)
            return;

        var configured = settings.Current.DownloadDirectory;
        if (!string.IsNullOrWhiteSpace(configured)
            && !SamePath(configured, _legacyDefaultDownloadDirectory)
            && !SamePath(configured, DefaultDownloadDirectory))
            return;

        Migrate(_legacyDefaultDownloadDirectory, DefaultDownloadDirectory);
        settings.Current.DownloadDirectory = DefaultDownloadDirectory;
        settings.Save();
    }

    private void Migrate(string? legacyDirectory, string currentDirectory)
    {
        if (legacyDirectory is null)
            return;

        try
        {
            MigrateDirectory(legacyDirectory, currentDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _migrationWarnings.Add($"Previous data was left in place because it could not be migrated: {ex.Message}");
        }
    }

    internal static void MigrateDirectory(string legacyDirectory, string currentDirectory)
    {
        legacyDirectory = Path.GetFullPath(legacyDirectory);
        currentDirectory = Path.GetFullPath(currentDirectory);
        if (!Directory.Exists(legacyDirectory) || SamePath(legacyDirectory, currentDirectory))
            return;

        if (!Directory.Exists(currentDirectory))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(currentDirectory)!);
            Directory.Move(legacyDirectory, currentDirectory);
            return;
        }

        foreach (var source in EnumerateRegularFiles(legacyDirectory))
        {
            var destination = Path.Combine(currentDirectory, Path.GetRelativePath(legacyDirectory, source.FullName));
            if (File.Exists(destination))
                continue;
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            source.CopyTo(destination);
        }
    }

    private static IEnumerable<FileInfo> EnumerateRegularFiles(string root)
    {
        var pending = new Stack<DirectoryInfo>([new DirectoryInfo(root)]);
        while (pending.Count > 0)
        {
            foreach (var entry in pending.Pop().EnumerateFileSystemInfos())
            {
                if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                    continue;
                if (entry is DirectoryInfo directory)
                    pending.Push(directory);
                else if (entry is FileInfo file)
                    yield return file;
            }
        }
    }

    private static bool SamePath(string first, string second) =>
        string.Equals(Path.GetFullPath(first).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(second).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private static string GetDownloadsFolder()
    {
        var downloads = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        if (OperatingSystem.IsWindows() && SHGetKnownFolderPath(downloads, 0, IntPtr.Zero, out var pathPtr) == 0)
        {
            try
            {
                var path = Marshal.PtrToStringUni(pathPtr);
                if (!string.IsNullOrEmpty(path))
                    return path;
            }
            finally
            {
                Marshal.FreeCoTaskMem(pathPtr);
            }
        }

        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsLinux() && TryReadXdgDownloadDirectory(Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"), userProfile) is { } xdgDownloads)
            return xdgDownloads;

        return Path.Combine(userProfile, "Downloads");
    }

    internal static string? TryReadXdgDownloadDirectory(string? xdgConfigHome, string userProfile)
    {
        if (string.IsNullOrWhiteSpace(userProfile))
            return null;
        var configRoot = string.IsNullOrWhiteSpace(xdgConfigHome)
            ? Path.Combine(userProfile, ".config")
            : xdgConfigHome;
        var userDirsFile = Path.Combine(configRoot, "user-dirs.dirs");
        if (!File.Exists(userDirsFile))
            return null;
        try
        {
            foreach (var rawLine in File.ReadLines(userDirsFile))
            {
                var line = rawLine.Trim();
                if (!line.StartsWith("XDG_DOWNLOAD_DIR=", StringComparison.Ordinal))
                    continue;
                var value = line["XDG_DOWNLOAD_DIR=".Length..].Trim();
                if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
                    value = value[1..^1];
                if (value.StartsWith("$HOME/", StringComparison.Ordinal))
                    value = Path.Combine(userProfile, value["$HOME/".Length..]);
                else if (value == "$HOME")
                    value = userProfile;
                if (!string.IsNullOrWhiteSpace(value) && Path.IsPathRooted(value))
                    return value;
            }
        }
        catch (IOException)
        {
        }
        return null;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint flags, IntPtr token, out IntPtr path);
}
