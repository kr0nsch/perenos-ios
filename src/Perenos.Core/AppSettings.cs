using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Perenos.Core;

public enum VersionPolicy
{
    /// <summary>Install the newest version the App Store offers.</summary>
    Latest,

    /// <summary>Install exactly the version found on the source iPhone, when Apple still serves it.</summary>
    SameAsSource,
}

public enum ThemePreference
{
    System,
    Light,
    Dark,
}

public sealed class AppSettings
{
    /// <summary>Folder for downloaded IPA files; null means the default for this copy.</summary>
    public string? DownloadDirectory { get; set; }

    public bool KeepDownloads { get; set; } = true;

    /// <summary>Check GitHub in the background and install verified updates seamlessly.</summary>
    public bool AutoUpdate { get; set; } = true;

    public VersionPolicy VersionPolicy { get; set; } = VersionPolicy.Latest;

    /// <summary>Let ipatool add free apps to the signed-in account when they are not in its purchases yet.</summary>
    public bool AcquireFreeLicenses { get; set; } = true;

    public ThemePreference Theme { get; set; } = ThemePreference.System;

    /// <summary>Skip decorative transitions. Task progress and waiting states remain visible.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Empty for the system display language, otherwise a BCP-47 tag such as "ru-RU".</summary>
    public string Language { get; set; } = "";

    /// <summary>Email of the Apple Account currently in use; empty means no explicit selection.</summary>
    public string ActiveAccount { get; set; } = "";

    /// <summary>Apple Accounts signed in on this copy, for quick switching.</summary>
    public List<string> KnownAccounts { get; set; } = [];

    /// <summary>Directory keys for successful sign-ins, indexed by normalized account email.</summary>
    public Dictionary<string, string> AccountHomeKeys { get; set; } = [];
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;

public sealed class SettingsStore
{
    private readonly string _path;
    private readonly Lock _gate = new();

    public SettingsStore(string path)
    {
        _path = path;
        Current = Load(path);
    }

    public AppSettings Current { get; }

    /// <summary>Persists <see cref="Current"/>; expected IO failures are logged and skipped instead of crashing the caller.</summary>
    public void Save()
    {
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                var temp = _path + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(Current, SettingsJsonContext.Default.AppSettings));
                File.Move(temp, _path, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppLog.Warn("Settings could not be saved; keeping the previous file.", ex);
            }
        }
    }

    private static AppSettings Load(string path)
    {
        try
        {
            if (File.Exists(path) &&
                JsonSerializer.Deserialize(File.ReadAllText(path), SettingsJsonContext.Default.AppSettings) is { } settings)
            {
                // JSON can contain null and out-of-range numbers even for non-nullable properties.
                // Repair individual fields without losing valid preferences or session mappings.
                settings.ActiveAccount = settings.ActiveAccount?.Trim() ?? "";
                settings.KnownAccounts = (settings.KnownAccounts ?? [])
                    .Where(email => !string.IsNullOrWhiteSpace(email)).Select(email => email.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                settings.AccountHomeKeys = (settings.AccountHomeKeys ?? [])
                    .Where(pair => !string.IsNullOrWhiteSpace(pair.Key) && pair.Value is not null)
                    .ToDictionary();
                if (!Enum.IsDefined(settings.VersionPolicy))
                    settings.VersionPolicy = VersionPolicy.Latest;
                if (!Enum.IsDefined(settings.Theme))
                    settings.Theme = ThemePreference.System;
                settings.Language ??= "";
                try { _ = CultureInfo.GetCultureInfo(settings.Language); }
                catch (CultureNotFoundException) { settings.Language = ""; }
                if (!string.IsNullOrWhiteSpace(settings.DownloadDirectory))
                {
                    try { _ = Path.GetFullPath(settings.DownloadDirectory); }
                    catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
                    {
                        settings.DownloadDirectory = null;
                    }
                }
                return settings;
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            AppLog.Warn($"Settings file is unreadable and will be replaced: {ex.Message}");
        }

        return new AppSettings();
    }
}
