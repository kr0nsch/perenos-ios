using System.Reflection;
using Perenos.Core;
using Perenos.Core.Catalog;
using Perenos.Core.Devices;
using Perenos.Core.Ipatool;
using Perenos.Core.Storefront;
using Perenos.Core.Transfer;
using Perenos.Demo;

namespace Perenos.Services;

/// <summary>Long-lived services shared by the whole app.</summary>
public sealed class AppServices : IDisposable
{
    private readonly string? _demoDownloads;
    private readonly IpatoolSessions? _sessions;

    private AppServices(AppPaths paths, SettingsStore settings)
    {
        Paths = paths;
        IsDemo = paths.IsDemo;
        Settings = settings;
        IStorefrontCatalog storefront;

        if (IsDemo)
        {
            // Simulated iPhones and App Store for UI work and screenshots; touches nothing real.
            var backend = new DemoBackend();
            AppStore = backend;
            Devices = backend;
            Watcher = backend;
            storefront = backend;
            _demoDownloads = paths.DefaultDownloadDirectory;
            DemoBackend.PrepareSavedApps(_demoDownloads, HasFlag("--demo-saved") || DemoEnvironmentEnabled("DEMO_SAVED"));
        }
        else
        {
            _sessions = new IpatoolSessions(paths, settings);
            AppStore = new IpatoolClient(paths.IpatoolExecutable, _sessions.Home);
            Devices = new DeviceService(paths.PairRecordsDirectory);
            Watcher = new DeviceWatcher();
            storefront = new StorefrontCatalog();
        }

        Transfers = new TransferRunner(AppStore, Devices);
        StorefrontScanner = new UnavailableAppScanner(AppStore, storefront);
        RestorableAppScanner = IsDemo
            ? new RestorableAppScanner(AppStore, storefront, RussianServiceCatalog.LoadDefault())
            : new RestorableAppScanner(AppStore, storefront,
                liveServices: new RussianServiceCatalog(Path.Combine(Paths.DataDirectory, "russian-app-catalog.json")));
    }

    public static string Version { get; } =
        typeof(AppServices).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    public const string RepositoryUrl = "https://github.com/kr0nsch/perenos-ios";

    public string AppVersion => Version;

    public static int BuildNumber { get; } =
        System.Version.TryParse(typeof(AppServices).Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version, out var fileVersion)
            ? Math.Max(0, fileVersion.Revision) : 0;

    public AppPaths Paths { get; }

    public bool IsDemo { get; }

    public SettingsStore Settings { get; }

    public IAppStoreClient AppStore { get; }

    public IDeviceService Devices { get; }

    public IDeviceWatcher Watcher { get; }

    public TransferRunner Transfers { get; }

    public UnavailableAppScanner StorefrontScanner { get; }

    public RestorableAppScanner RestorableAppScanner { get; }

    public string IconsDirectory => Paths.IconsDirectory;

    public string DownloadDirectory =>
        _demoDownloads
        ?? (string.IsNullOrWhiteSpace(Settings.Current.DownloadDirectory) ? Paths.DefaultDownloadDirectory : Settings.Current.DownloadDirectory);

    public static AppServices Create()
    {
        var paths = AppPaths.Detect();
        paths.EnsureCreated();
        AppLog.Initialize(paths.LogsDirectory);
        var settings = new SettingsStore(paths.SettingsFile);
        paths.MigrateLegacyDownloadDirectory(settings);
        foreach (var warning in paths.MigrationWarnings)
            AppLog.Warn(warning);
        if (paths.IsDemo)
        {
            if (Enum.TryParse<ThemePreference>(Environment.GetEnvironmentVariable("PERENOS_THEME"), ignoreCase: true, out var theme))
                settings.Current.Theme = theme;
            if (Environment.GetEnvironmentVariable("PERENOS_LANGUAGE") is { } language && (language == "en-US" || language == "ru-RU"))
                settings.Current.Language = language;
        }
        return new AppServices(paths, settings);
    }

    /// <summary>Switches the App Store client to another Apple Account's private home.</summary>
    public void SwitchAccount(string email)
    {
        if (_sessions is null || AppStore is not IpatoolClient client || string.IsNullOrWhiteSpace(email))
            return;
        _sessions.SelectAccount(email);
        client.UseHome(_sessions.Home);
    }

    public void PrepareAccountSignIn(string email)
    {
        if (_sessions is null || AppStore is not IpatoolClient client)
            return;
        var home = _sessions.Home;
        _sessions.PrepareLogin(email);
        if (home != _sessions.Home)
            client.UseHome(_sessions.Home);
    }

    public async Task<IpatoolAccount?> GetAccountAsync()
    {
        if (_sessions is null || AppStore is not IpatoolClient client)
            return await AppStore.GetAccountAsync();

        var home = _sessions.Home;
        var account = await _sessions.RestoreAsync(path => path == home
            ? client.GetAccountAsync()
            : new IpatoolClient(Paths.IpatoolExecutable, path).GetAccountAsync());
        if (account is not null && home != _sessions.Home)
            client.UseHome(_sessions.Home);
        return account;
    }

    /// <summary>Records a signed-in account for quick switching and makes it active.</summary>
    public void RememberAccount(string email)
    {
        if (_sessions is not null)
        {
            _sessions.RememberAccount(email);
            return;
        }
        if (string.IsNullOrWhiteSpace(email))
            return;
        if (!Settings.Current.KnownAccounts.Contains(email, StringComparer.OrdinalIgnoreCase))
            Settings.Current.KnownAccounts.Add(email);
        Settings.Current.ActiveAccount = email;
        Settings.Save();
    }

    public void Dispose() => Watcher.Dispose();

    private static bool DemoEnvironmentEnabled(string suffix) =>
        Environment.GetEnvironmentVariable($"PERENOS_{suffix}") == "1"
        || Environment.GetEnvironmentVariable($"{AppPaths.LegacyProductFolderName.ToUpperInvariant()}_{suffix}") == "1";

    private static bool HasFlag(string flag) => Environment.GetCommandLineArgs().Any(a => a.Equals(flag, StringComparison.OrdinalIgnoreCase));
}
