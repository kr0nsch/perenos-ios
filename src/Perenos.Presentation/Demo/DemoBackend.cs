using System.IO.Compression;
using System.Text;
using Perenos.Core;
using Perenos.Core.Devices;
using Perenos.Core.Ipatool;
using Perenos.Core.Library;

namespace Perenos.Demo;

/// <summary>
/// Simulated iPhones and App Store, enabled with <c>--demo</c>. Used to develop the UI and to
/// take screenshots without hardware or an Apple Account. Devices and account are fictional;
/// the app list uses real Russian App Store titles (with real icons where available) so the
/// demos show the services people actually restore.
/// </summary>
internal sealed class DemoBackend : IAppStoreClient, IStorefrontCatalog, IDeviceService, IDeviceWatcher
{
    private const string SourceUdid = "00008110-DEMO0000000000A1";
    private const string TargetUdid = "00008140-DEMO0000000000B2";

    private static readonly (string Name, string Developer, string Bundle, long Size, bool Paid, long Id)[] Catalog =
    [
        ("СберБанк Онлайн", "ПАО Сбербанк", "ru.sberbank.online", 245_000_000, false, 492224193),
        ("Авито", "Авито", "ru.avito.app", 182_000_000, false, 417281773),
        ("ВКонтакте", "VK", "com.vk.vkclient", 210_700_000, false, 564177498),
        ("Альфа-Банк", "АО Альфа-Банк", "ru.alphabank.mobile", 196_400_000, false, 353127685),
        ("ВТБ Онлайн", "Банк ВТБ (ПАО)", "ru.vtb24.mobilebanking.iphone", 173_800_000, false, 472951966),
        ("Т-Банк", "АО ТБанк", "ru.tinkoff.banking", 164_900_000, false, 455652438),
        ("MAX", "VK", "ru.oneme.app", 96_400_000, false, 6739530834),
        ("Домклик", "Центр недвижимости от Сбербанка", "ru.domclick.mortgage", 121_300_000, false, 1143031400),
        ("АЗС Лукойл", "ПАО ЛУКОЙЛ", "eae.potemka.LUKOIL", 88_200_000, false, 959900548),
        ("Одноклассники", "VK", "ru.odnoklassniki.ios", 143_800_000, false, 398465290),
        ("Почта Mail.ru", "VK", "ru.mail.mail", 131_500_000, false, 511310430),
        ("VK Музыка", "VK", "com.music.vk", 118_600_000, false, 1054372220),
        ("VK Видео", "VK", "com.vk.vkvideo.prod", 104_300_000, false, 6447614666),
        ("СберБизнес", "ПАО Сбербанк", "ru.sberbank.sbbol", 152_900_000, false, 899985834),
    ];

    // Delisted from the Russian storefront in the demo, mirroring the real catalog.
    private static readonly long[] Delisted = [492224193, 417281773, 564177498, 353127685, 472951966, 455652438, 1054372220, 6447614666];

    private readonly DateTime _started = DateTime.UtcNow;
    private readonly Timer _timer;
    private readonly Dictionary<string, List<InstalledApp>> _installed = new();
    private readonly object _installedGate = new();
    private IReadOnlyList<ConnectedDevice> _devices = [];
    private bool _targetTrusted;
    private IpatoolAccount? _account;

    public DemoBackend()
    {
        _timer = new Timer(_ => Tick(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public event EventHandler? Changed;

    public bool IsAvailable => true;

    public IReadOnlyList<ConnectedDevice> Devices => _devices;

    public bool? ServiceAvailable => true;

    public void Start() => _timer.Change(500, 500);

    public void Dispose() => _timer.Dispose();

    // Devices ----------------------------------------------------------------------------

    public async Task<DeviceInfo> GetInfoAsync(string udid, CancellationToken cancellationToken = default)
    {
        await Task.Delay(500, cancellationToken);
        return udid == SourceUdid
            ? new DeviceInfo(udid, "Anna’s iPhone", "iPhone12,1", "iPhone 11", "18.6", DeviceTrust.Trusted, 128_000_000_000, 21_400_000_000)
            : new DeviceInfo(udid, "iPhone 17 Pro", "iPhone18,1", "iPhone 17 Pro", "26.1",
                _targetTrusted ? DeviceTrust.Trusted : DeviceTrust.NotTrusted, 256_000_000_000, _targetTrusted ? 231_800_000_000 : null);
    }

    public async Task<bool> TrustAsync(string udid, IProgress<DeviceTrust>? progress, CancellationToken cancellationToken = default)
    {
        progress?.Report(DeviceTrust.Locked);
        await Task.Delay(1500, cancellationToken);
        progress?.Report(DeviceTrust.NotTrusted);
        await Task.Delay(2500, cancellationToken);
        _targetTrusted = true;
        return true;
    }

    public async Task<IReadOnlyList<InstalledApp>> GetUserAppsAsync(string udid, CancellationToken cancellationToken = default)
    {
        await Task.Delay(1200, cancellationToken);
        lock (_installedGate)
            return InstalledApps(udid).OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public async Task LoadIconsAsync(string udid, IReadOnlyList<string> bundleIds, Action<string, byte[]> onIcon, CancellationToken cancellationToken = default)
    {
        foreach (var id in bundleIds)
        {
            await Task.Delay(40, cancellationToken);
            var index = Array.FindIndex(Catalog, a => a.Bundle == id);
            var app = Catalog[Math.Max(0, index)];
            onIcon(id, DemoIcons.Create(app.Id, Math.Max(0, index)));
        }
    }

    public async Task InstallAsync(string udid, string ipaPath, IProgress<InstallProgress>? progress, CancellationToken cancellationToken = default)
    {
        for (var i = 1; i <= 20; i++)
        {
            await Task.Delay(45, cancellationToken);
            progress?.Report(new InstallProgress(InstallPhase.Uploading, i / 20.0));
        }

        foreach (var percent in new[] { 5, 15, 30, 50, 70, 90, 100 })
        {
            await Task.Delay(130, cancellationToken);
            progress?.Report(new InstallProgress(InstallPhase.Installing, percent / 100.0));
        }

        var package = IpaPackage.Read(ipaPath);
        var known = Catalog.FirstOrDefault(app => app.Bundle == package.BundleId);
        lock (_installedGate)
        {
            var apps = InstalledApps(udid);
            apps.RemoveAll(app => app.BundleId == package.BundleId);
            apps.Add(new InstalledApp(package.BundleId,
                string.IsNullOrEmpty(known.Name) ? package.BundleId : known.Name,
                package.Version, known.Developer, package.AppStoreId, null, _account?.Email ?? "anna@example.com",
                package.MinimumOsVersion, known.Size));
        }
    }

    public Task<bool> UninstallAsync(string udid, string bundleId, CancellationToken cancellationToken = default)
    {
        lock (_installedGate)
            InstalledApps(udid).RemoveAll(app => app.BundleId == bundleId);
        return Task.FromResult(true);
    }

    private List<InstalledApp> InstalledApps(string udid)
    {
        if (_installed.TryGetValue(udid, out var apps))
            return apps;
        apps = udid == TargetUdid
            ?
            [
                new InstalledApp(Catalog[1].Bundle, Catalog[1].Name, VersionOf(1), Catalog[1].Developer, Catalog[1].Id, null, "anna@example.com", "16.0", Catalog[1].Size),
                new InstalledApp(Catalog[6].Bundle, Catalog[6].Name, "1.0.0", Catalog[6].Developer, Catalog[6].Id, null, "anna@example.com", "16.0", Catalog[6].Size),
            ]
            : Catalog.Select((a, i) => new InstalledApp(
                a.Bundle, a.Name, VersionOf(i), a.Developer, a.Id, $"8{i:000}000", "anna@example.com", "16.0", a.Size)).ToList();
        _installed[udid] = apps;
        return apps;
    }

    // App Store --------------------------------------------------------------------------

    public Task<IpatoolAccount?> GetAccountAsync(CancellationToken cancellationToken = default) => Task.FromResult(_account);

    public Task<IReadOnlyList<OwnedApp>> GetOwnedAppsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OwnedApp>>(Catalog.Select((app, index) => new OwnedApp(
            app.Id, app.Bundle, app.Name, VersionOf(index), DateTimeOffset.UtcNow.AddDays(-index))).ToList());

    public async Task<IReadOnlySet<long>> GetAvailableAppIdsAsync(
        IEnumerable<long> appIds, string storefront, CancellationToken cancellationToken = default)
    {
        await Task.Delay(900, cancellationToken);
        return appIds.Where(id => !Delisted.Contains(id)).ToHashSet();
    }

    public async Task<LoginResult> LoginAsync(string email, string password, string? authCode, CancellationToken cancellationToken = default)
    {
        await Task.Delay(1200, cancellationToken);
        if (string.IsNullOrWhiteSpace(authCode))
            return new LoginResult(LoginStatus.CodeRequired);
        _account = new IpatoolAccount(email, "Anna Example");
        return new LoginResult(LoginStatus.SignedIn, _account);
    }

    public Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        _account = null;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> GetVersionsAsync(long appId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var index = Array.FindIndex(Catalog, item => item.Id == appId);
        return Task.FromResult<IReadOnlyList<string>>(index < 0 ? [] : [$"8{index:000}001", $"8{index:000}002", $"8{index:000}003"]);
    }

    public Task<AppVersionInfo> GetVersionMetadataAsync(long appId, string externalVersionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var index = Math.Max(0, Array.FindIndex(Catalog, item => item.Id == appId));
        var version = externalVersionId[^1] switch { '1' => "1.0.0", '2' => "1.5.0", _ => VersionOf(index) };
        return Task.FromResult(new AppVersionInfo(externalVersionId, version, MinimumOsVersion: externalVersionId.EndsWith('1') ? "15.0" : "16.0"));
    }

    public async Task<string> DownloadAsync(DownloadRequest request, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken = default)
    {
        var app = Catalog.FirstOrDefault(a => a.Id == request.AppId);
        if (app.Id == 0)
            throw new IpatoolException(IpatoolErrorKind.LicenseRequired, "This app is not in the demo account's purchases.");
        await Task.Delay(400, cancellationToken);
        if (app.Paid)
            throw new IpatoolException(IpatoolErrorKind.PaidAppNotSupported, "purchasing paid apps is not supported");

        var total = Math.Max(app.Size, 20_000_000) / 3;
        for (var i = 1; i <= 25; i++)
        {
            await Task.Delay(70, cancellationToken);
            progress?.Report(new DownloadProgress(DownloadPhase.Downloading, i / 25.0, total * i / 25));
        }

        progress?.Report(new DownloadProgress(DownloadPhase.Finalizing, 1, total));
        await Task.Delay(300, cancellationToken);
        var version = request.ExternalVersionId is { Length: > 0 } id
            ? await GetVersionMetadataAsync(request.AppId, id, cancellationToken)
            : null;
        WriteFakeIpa(request.OutputPath, request.BundleId, version);
        return request.OutputPath;
    }

    /// <summary>
    /// Fills the demo folder with a few saved apps, as if "Transfer Later" had been used before.
    /// AppPaths allocates a private folder per launch. Leave all existing content intact.
    /// </summary>
    public static void PrepareSavedApps(string folder, bool withSavedApps)
    {
        try
        {
            Directory.CreateDirectory(folder);
            if (!withSavedApps)
                return;
            foreach (var index in new[] { 0, 1, 2, 3, 4, 6, 7, 8, 9, 10, 11 })
            {
                var path = Path.Combine(folder, $"{Catalog[index].Name} {VersionOf(index)}.ipa");
                if (!File.Exists(path))
                    WriteFakeIpa(path, Catalog[index].Bundle);
            }
        }
        catch (IOException)
        {
            // Another demo instance is using the folder; the list just stays as it is.
        }
    }

    private static string VersionOf(int index) => $"{2 + index % 5}.{index * 3 % 10}.{index % 4}";

    /// <summary>An .ipa with real-looking metadata and icon, so saved demo apps list like real ones.</summary>
    private static void WriteFakeIpa(string path, string bundleId, AppVersionInfo? version = null)
    {
        var index = Math.Max(0, Array.FindIndex(Catalog, a => a.Bundle == bundleId));
        var app = Catalog[index];
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        WriteText(zip, "Payload/Demo.app/Info.plist", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <plist version="1.0"><dict>
            <key>CFBundleIdentifier</key><string>{bundleId}</string>
            <key>CFBundleDisplayName</key><string>{app.Name}</string>
            <key>CFBundleShortVersionString</key><string>{version?.DisplayVersion ?? VersionOf(index)}</string>
            <key>MinimumOSVersion</key><string>{version?.MinimumOsVersion ?? "16.0"}</string>
            </dict></plist>
            """);
        WriteText(zip, "iTunesMetadata.plist", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <plist version="1.0"><dict>
            <key>itemName</key><string>{app.Name}</string>
            <key>artistName</key><string>{app.Developer.Replace("&", "&amp;")}</string>
            <key>itemId</key><integer>{app.Id}</integer>
            <key>apple-id</key><string>anna@example.com</string>
            </dict></plist>
            """);
        WriteText(zip, "Payload/Demo.app/SC_Info/Demo.sinf", "demo");
        using var icon = zip.CreateEntry("Payload/Demo.app/AppIcon60x60@2x.png").Open();
        icon.Write(DemoIcons.Create(app.Id, index));
    }

    /// <summary>Demo files are tiny; show the sizes the apps would really have.</summary>
    public static LibraryScan WithRealisticSizes(LibraryScan scan)
    {
        static SavedApp Resize(SavedApp a) => Array.FindIndex(Catalog, c => c.Bundle == a.BundleId) is var i and >= 0
            ? a with { SizeBytes = Catalog[i].Size * 7 / 10 }
            : a;
        return scan with { Apps = scan.Apps.Select(Resize).ToList(), Versions = scan.Versions.Select(Resize).ToList() };
    }

    private static void WriteText(ZipArchive zip, string name, string text)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(text);
    }

    private void Tick()
    {
        var elapsed = DateTime.UtcNow - _started;
        List<ConnectedDevice> devices = [];
        if (elapsed > TimeSpan.FromSeconds(1))
            devices.Add(new ConnectedDevice(SourceUdid, 1));
        if (elapsed > TimeSpan.FromSeconds(4))
            devices.Add(new ConnectedDevice(TargetUdid, 2));
        if (devices.Count == _devices.Count)
            return;
        _devices = devices;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
