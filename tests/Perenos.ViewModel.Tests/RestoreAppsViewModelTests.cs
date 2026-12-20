using Perenos.Core;
using Perenos.Core.Devices;
using Perenos.Core.Ipatool;
using Perenos.Core.Storefront;
using Perenos.Services;
using Perenos.ViewModels;

namespace Perenos.ViewModel.Tests;

public sealed class RestoreAppsViewModelTests
{
    [Fact]
    public async Task ListsOnlyPurchasesMissingFromTheRussianStoreWithoutSelectingThem()
    {
        var store = new FakeStore
        {
            Owned =
            [
                new OwnedApp(1, "app.listed", "Listed", "1.0", null),
                new OwnedApp(2, "app.installed", "Installed", "1.0", null),
                new OwnedApp(3, "app.removed", "Removed", "3.0", null),
            ],
        };
        var devices = new FakeDevices { Installed = [App(2, "Installed", "2.0")] };
        var vm = new RestoreAppsViewModel(devices, new RestorableAppScanner(store, new FakeCatalog { Available = new HashSet<long> { 1 } }), new IconCache(), new TestDispatcher());

        await vm.LoadAsync(Target());

        Assert.Equal(2, vm.TotalCount);
        Assert.Equal(0, vm.SelectedCount);
        Assert.Equal("Restore_Update", vm.Visible.Single(item => item.App.AppStoreId == 2).Caption);
        Assert.Equal("2.0", vm.Visible.Single(item => item.App.AppStoreId == 2).App.Version);
        Assert.Equal("Restore_Reinstall", vm.Visible.Single(item => item.App.AppStoreId == 3).Caption);
        Assert.DoesNotContain(vm.Visible, item => item.App.AppStoreId == 1);
        Assert.True(vm.Visible.Single(item => item.App.AppStoreId == 2).IsUnavailableInRussia);
        Assert.True(vm.Visible.Single(item => item.App.AppStoreId == 3).IsUnavailableInRussia);
    }

    [Fact]
    public async Task HistoryFailureNeverFallsBackToInstalledApps()
    {
        var store = new FakeStore { Error = new IpatoolException(IpatoolErrorKind.Unknown, "purchase history returned HTTP 401") };
        var devices = new FakeDevices { Installed = [App(2, "Installed", "2.0")] };
        var vm = new RestoreAppsViewModel(devices, new RestorableAppScanner(store, new FakeCatalog()), new IconCache(), new TestDispatcher());

        await vm.LoadAsync(Target());

        Assert.Equal("Restore_HistoryFailed", vm.Error);
        Assert.Empty(vm.Visible);
        Assert.False(vm.HasSelection);
        Assert.False(vm.NeedsSignIn);
    }

    [Fact]
    public async Task ExpiredSessionCanBeRetriedAfterSignIn()
    {
        var store = new FakeStore { Error = new IpatoolException(IpatoolErrorKind.SessionExpired, "expired") };
        var vm = new RestoreAppsViewModel(new FakeDevices(), new RestorableAppScanner(store, new FakeCatalog()), new IconCache(), new TestDispatcher());

        await vm.LoadAsync(Target());
        Assert.True(vm.NeedsSignIn);

        store.Error = null;
        store.Owned = [new OwnedApp(1, "app.one", "Owned", "1.0", null)];
        await vm.LoadAsync(Target());

        Assert.False(vm.NeedsSignIn);
        Assert.Null(vm.Error);
        Assert.Equal(1, vm.TotalCount);
    }

    [Fact]
    public async Task ShowsOnlyUnavailablePurchasesAndCatalogCandidatesTogether()
    {
        var store = new FakeStore
        {
            Owned =
            [
                new OwnedApp(1, "app.listed", "Listed", "1.0", null),
                new OwnedApp(2, "app.installed", "Installed", "1.0", null),
                new OwnedApp(3, "app.removed", "Removed", "3.0", null),
            ],
        };
        var services = new[]
        {
            new Perenos.Core.Catalog.RussianServiceApp(3, "app.removed", "Removed", "Family", null, "other", null),
            new Perenos.Core.Catalog.RussianServiceApp(1054372220, "", "ВК Музыка", "ВК Музыка", "VK Музыка", "music", null),
            new Perenos.Core.Catalog.RussianServiceApp(4, "app.listed.candidate", "Listed candidate", "Family", null, "other", null, ListedInRussia: true),
        };
        var devices = new FakeDevices { Installed = [App(2, "Installed", "2.0")] };
        var vm = new RestoreAppsViewModel(devices, new RestorableAppScanner(store, new FakeCatalog { Available = new HashSet<long> { 1 } }, services), new IconCache(), new TestDispatcher());
        await vm.LoadAsync(Target());

        Assert.Equal(3, vm.TotalCount);
        Assert.Equal(3, vm.Visible.Count);
        Assert.Equal(0, vm.SelectedCount);
        var candidate = vm.Visible.Single(item => item.App.AppStoreId == 1054372220);
        Assert.Equal("Restore_CatalogCandidate", candidate.Caption);
        Assert.True(candidate.IsUnavailableInRussia);

        vm.ToggleSelectAllCommand.Execute(null);
        Assert.Equal(3, vm.SelectedCount);
        Assert.Equal(new long[] { 2, 3, 1054372220 }, vm.SelectedApps.Select(app => app.AppStoreId.GetValueOrDefault()).Order().ToArray());

        vm.ClearSelection();
        vm.SearchText = "VK";
        Assert.Equal(0, vm.SelectedCount);
        Assert.Single(vm.Visible);
        vm.ToggleSelectAllCommand.Execute(null);
        Assert.Equal(1054372220, Assert.Single(vm.SelectedApps).AppStoreId);
    }

    [Fact]
    public async Task PurchaseAndCatalogFiltersNeverSelectHiddenItems()
    {
        var store = new FakeStore { Owned = [new OwnedApp(2, "app.two", "Zulu", "1.0", null)] };
        var services = new[] { new Perenos.Core.Catalog.RussianServiceApp(7, "", "Alpha", "Family", null, "other", null) };
        var vm = new RestoreAppsViewModel(new FakeDevices(), new RestorableAppScanner(store, new FakeCatalog(), services), new IconCache(), new TestDispatcher());
        await vm.LoadAsync(Target());
        Assert.Equal("Zulu", vm.Visible.First().Name);
        vm.SetFilterCommand.Execute(RestoreFilter.Purchases);
        vm.ToggleSelectAllCommand.Execute(null);
        Assert.Equal(2, Assert.Single(vm.SelectedApps).AppStoreId);
        vm.Filter = RestoreFilter.Catalog;
        Assert.Equal("ID 7", Assert.Single(vm.Visible).Detail);
        Assert.Contains("Apps_HiddenSelection", vm.SelectionSummary);
        vm.ToggleSelectAllCommand.Execute(null);
        Assert.Equal(2, vm.SelectedCount);
        vm.SearchText = "not in catalog";
        Assert.True(vm.ShowNoMatches);
        Assert.False(vm.CanSelectVisible);
        vm.SetFilterCommand.Execute(RestoreFilter.Selected);
        Assert.Equal("", vm.SearchText);
        Assert.Equal(2, vm.VisibleCount);
        vm.Visible[0].IsSelected = false;
        Assert.Equal("Alpha", Assert.Single(vm.Visible).Name);
        vm.Reset();
        Assert.True(vm.ShowAll);
        Assert.False(vm.HasSelection);
    }

    [Theory]
    [InlineData("target", false, true)]
    [InlineData("another", false, false)]
    [InlineData("target", true, false)]
    public async Task FailedRefreshPreservesOnlyChoicesForTheSameDeviceAndSession(string device, bool reset, bool keep)
    {
        var store = new FakeStore { Owned = [new OwnedApp(7, "app.a", "Test", "1.0", null)] };
        var vm = new RestoreAppsViewModel(new FakeDevices(), new RestorableAppScanner(store, new FakeCatalog()), new IconCache(), new TestDispatcher());
        await vm.LoadAsync(Target());
        var first = Assert.Single(vm.Visible);
        first.IsSelected = true;
        first.PinVersionCommand.Execute(new AppVersionInfo("pinned", "2.0"));

        store.Error = new IpatoolException(IpatoolErrorKind.Network, "Offline");
        await vm.LoadAsync(Target(), refresh: true);
        Assert.True(vm.HasError);
        Assert.False(vm.HasSelection);

        if (reset)
            vm.Reset();
        store.Error = null;
        await vm.LoadAsync(new DeviceItemViewModel(device, _ => Task.CompletedTask), refresh: true);
        var item = Assert.Single(vm.Visible);
        Assert.Equal(keep, item.IsSelected);
        Assert.Equal(keep, item.HasPinned);
    }

    [Fact]
    public async Task RefreshPreservesAPinnedBuildForTheSamePurchaseAndUpdatesCompatibility()
    {
        var store = new FakeStore { Owned = [new OwnedApp(7, "app.a", "Test", "1.0", null, "latest")] };
        var vm = new RestoreAppsViewModel(new FakeDevices(), new RestorableAppScanner(store, new FakeCatalog()), new IconCache(), new TestDispatcher());
        var target = Target();
        target.OsVersion = "17.0";
        await vm.LoadAsync(target);
        var item = Assert.Single(vm.Visible);
        item.IsSelected = true;
        item.PinVersionCommand.Execute(new AppVersionInfo("pinned", "2.0", MinimumOsVersion: "18.0"));
        Assert.True(item.HasOsWarning);
        await vm.LoadAsync(target, refresh: true);
        var refreshed = Assert.Single(vm.Visible);
        Assert.NotSame(item, refreshed);
        Assert.True(refreshed.HasOsWarning);
        Assert.Equal("pinned", Assert.Single(vm.SelectedApps).LatestExternalVersionId);
        refreshed.UnpinVersionCommand.Execute(null);
        Assert.False(refreshed.HasPinned);
        Assert.False(refreshed.HasOsWarning);
        Assert.Equal("latest", Assert.Single(vm.SelectedApps).LatestExternalVersionId);
    }

    [Fact]
    public async Task OfflineAvailabilityIsLabeledUntilARefreshSucceeds()
    {
        var store = new FakeStore { Owned = [new OwnedApp(2, "app.two", "Two", "1.0", null)] };
        var catalog = new FakeCatalog { Error = new HttpRequestException() };
        var services = new[] { new Perenos.Core.Catalog.RussianServiceApp(7, "", "Alpha", "Family", null, "other", null) };
        var vm = new RestoreAppsViewModel(new FakeDevices(), new RestorableAppScanner(store, catalog, services), new IconCache(), new TestDispatcher());
        await vm.LoadAsync(Target());
        Assert.Equal("Restore_PartialResults", vm.Footnote);
        Assert.Single(vm.Visible);
        catalog.Error = null;
        await vm.LoadAsync(Target(), refresh: true);
        Assert.Equal(2, vm.VisibleCount);
        Assert.False(vm.HasFootnote);
    }

    [Fact]
    public async Task CatalogTimeoutShowsNetworkErrorAndAllowsRetry()
    {
        var store = new FakeStore { Owned = [new OwnedApp(1, "app.one", "Owned", "1.0", null)] };
        var catalog = new FakeCatalog { Error = new TaskCanceledException("The catalog request timed out.") };
        var vm = new RestoreAppsViewModel(new FakeDevices(), new RestorableAppScanner(store, catalog), new IconCache(), new TestDispatcher());

        await vm.LoadAsync(Target());

        Assert.Equal("Restore_Network", vm.Error);
        Assert.False(vm.IsLoading);
        Assert.False(vm.ShowEmpty);
        Assert.Null(vm.LoadedFromUdid);

        catalog.Error = null;
        await vm.LoadAsync(Target());

        Assert.Null(vm.Error);
        Assert.Equal(1, vm.TotalCount);
    }

    [Fact]
    public async Task WarnsWhenDeviceIosIsOlderThanAppRequires()
    {
        var store = new FakeStore { Owned = [new OwnedApp(2, "app.2", "Installed", "1.0", null)] };
        var devices = new FakeDevices { Installed = [new InstalledApp("app.2", "Installed", "2.0", null, 2, null, null, "16.0", 100)] };
        var vm = new RestoreAppsViewModel(devices, new RestorableAppScanner(store, new FakeCatalog()), new IconCache(), new TestDispatcher());
        var target = Target();
        target.OsVersion = "15.0";

        await vm.LoadAsync(target);

        var item = vm.Visible.Single();
        Assert.True(item.HasOsWarning);
        Assert.Contains("16.0", item.OsWarning);
    }

    [Fact]
    public async Task NoOsWarningWhenDeviceIsNewEnough()
    {
        var store = new FakeStore { Owned = [new OwnedApp(2, "app.2", "Installed", "1.0", null)] };
        var devices = new FakeDevices { Installed = [new InstalledApp("app.2", "Installed", "2.0", null, 2, null, null, "16.0", 100)] };
        var vm = new RestoreAppsViewModel(devices, new RestorableAppScanner(store, new FakeCatalog()), new IconCache(), new TestDispatcher());
        var target = Target();
        target.OsVersion = "17.0";

        await vm.LoadAsync(target);

        Assert.False(vm.Visible.Single().HasOsWarning);
    }

    [Fact]
    public async Task VersionPickerListsBuildsNewestFirstAndPinsSelection()
    {
        var store = new FakeStore
        {
            Owned = [new OwnedApp(1, "app.one", "One", "1.0", null)],
            Versions = ["111", "222"],
        };
        var vm = new RestoreAppsViewModel(new FakeDevices(), new RestorableAppScanner(store, new FakeCatalog()), new IconCache(), new TestDispatcher());
        await vm.LoadAsync(Target());
        var item = vm.Visible.Single();

        await vm.LoadVersionsCommand.ExecuteAsync(item);

        Assert.Equal(2, item.Versions.Count);
        Assert.Equal("222", item.Versions[0].ExternalVersionId);
        Assert.Equal("9.9", item.Versions[0].DisplayVersion);

        item.PinVersionCommand.Execute(item.Versions[0]);

        Assert.Equal("222", item.App.LatestExternalVersionId);
        Assert.True(item.HasPinned);
        Assert.Equal("222", item.PinnedVersionId);
        Assert.Equal(Loc.Format("Restore_VersionPinned", "9.9", "222"), item.PinnedText);
        item.PinVersionCommand.Execute(item.Versions[1]);
        Assert.Equal("111", item.App.LatestExternalVersionId);
        Assert.Equal(Loc.Format("Restore_VersionPinned", "9.9", "111"), item.PinnedText);
        item.PinVersionCommand.Execute(new AppVersionInfo("333"));
        Assert.Equal(Loc.Format("Restore_BuildPinned", "333"), item.PinnedText);
        item.UnpinVersionCommand.Execute(null);
        Assert.Empty(item.PinnedText);
        Assert.Null(item.PinnedVersionId);
    }

    [Theory]
    [InlineData(IpatoolErrorKind.SessionExpired, "Restore_VersionsSignIn")]
    [InlineData(IpatoolErrorKind.Network, "Restore_VersionsFailed")]
    public async Task VersionPickerStopsAfterASharedFailure(IpatoolErrorKind failure, string message)
    {
        var store = new FakeStore
        {
            Owned = [new OwnedApp(1, "app.one", "One", "1.0", null)],
            Versions = ["111", "222", "333"],
            MetadataFailure = failure,
        };
        var vm = new RestoreAppsViewModel(new FakeDevices(), new RestorableAppScanner(store, new FakeCatalog()), new IconCache(), new TestDispatcher());
        await vm.LoadAsync(Target());
        var item = vm.Visible.Single();
        item.Versions.Add(new AppVersionInfo("stale"));

        await vm.LoadVersionsCommand.ExecuteAsync(item);

        Assert.Equal(1, store.MetadataCalls);
        Assert.Empty(item.Versions);
        Assert.Equal(Loc.Get(message), item.VersionMessage);
        Assert.False(item.IsLoadingVersions);

        store.MetadataFailure = IpatoolErrorKind.AppNotFound;
        await vm.LoadVersionsCommand.ExecuteAsync(item);
        Assert.Equal(4, store.MetadataCalls);
        Assert.Equal(["333", "222", "111"], item.Versions.Select(info => info.ExternalVersionId));
        Assert.False(item.HasVersionMessage);
    }

    [Fact]
    public async Task ClosingThePickerCancelsVersionLoadAndUnblocksTheButton()
    {
        var store = new FakeStore
        {
            Owned = [new OwnedApp(1, "app.one", "One", "1.0", null)],
            Versions = ["111"],
            BlockVersions = true,
        };
        var vm = new RestoreAppsViewModel(new FakeDevices(), new RestorableAppScanner(store, new FakeCatalog()), new IconCache(), new TestDispatcher());
        await vm.LoadAsync(Target());
        var item = vm.Visible.Single();

        var load = vm.LoadVersionsCommand.ExecuteAsync(item);
        Assert.True(item.IsLoadingVersions);
        Assert.False(vm.LoadVersionsCommand.CanExecute(item));

        item.IsVersionsOpen = true;
        item.IsVersionsOpen = false;
        await load;

        Assert.False(item.IsLoadingVersions);
        Assert.True(vm.LoadVersionsCommand.CanExecute(item));
    }

    [Fact]
    public async Task CancelVersionsCommandStopsALongVersionLoad()
    {
        var store = new FakeStore
        {
            Owned = [new OwnedApp(1, "app.one", "One", "1.0", null)],
            Versions = ["111"],
            BlockVersions = true,
        };
        var vm = new RestoreAppsViewModel(new FakeDevices(), new RestorableAppScanner(store, new FakeCatalog()), new IconCache(), new TestDispatcher());
        await vm.LoadAsync(Target());
        var item = vm.Visible.Single();

        var load = vm.LoadVersionsCommand.ExecuteAsync(item);
        Assert.True(item.IsLoadingVersions);

        vm.CancelVersionsCommand.Execute(null);
        await load;

        Assert.False(item.IsLoadingVersions);
        Assert.True(vm.LoadVersionsCommand.CanExecute(item));
    }

    private static DeviceItemViewModel Target() => new("target", _ => Task.CompletedTask);

    private static InstalledApp App(long id, string name, string version) =>
        new($"app.{id}", name, version, null, id, null, "owner@example.com", null, 100);

    private sealed class FakeStore : IAppStoreClient
    {
        public IReadOnlyList<OwnedApp> Owned { get; set; } = [];

        public Exception? Error { get; set; }

        public bool IsAvailable => true;

        public Task<IpatoolAccount?> GetAccountAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<OwnedApp>> GetOwnedAppsAsync(CancellationToken cancellationToken = default) =>
            Error is null ? Task.FromResult(Owned) : Task.FromException<IReadOnlyList<OwnedApp>>(Error);

        public Task<LoginResult> LoginAsync(string email, string password, string? authCode, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task SignOutAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<string> DownloadAsync(DownloadRequest request, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public IReadOnlyList<string> Versions { get; set; } = [];

        public bool BlockVersions { get; set; }

        public Task<IReadOnlyList<string>> GetVersionsAsync(long appId, CancellationToken cancellationToken = default)
        {
            if (!BlockVersions)
                return Task.FromResult(Versions);
            var pending = new TaskCompletionSource<IReadOnlyList<string>>();
            cancellationToken.Register(() => pending.TrySetCanceled());
            return pending.Task;
        }

        public IpatoolErrorKind? MetadataFailure { get; set; }
        public int MetadataCalls { get; private set; }

        public Task<AppVersionInfo> GetVersionMetadataAsync(long appId, string externalVersionId, CancellationToken cancellationToken = default)
        {
            MetadataCalls++;
            return MetadataFailure is { } failure
                ? Task.FromException<AppVersionInfo>(new IpatoolException(failure, "Metadata unavailable."))
                : Task.FromResult(new AppVersionInfo(externalVersionId, "9.9", null, "15.0"));
        }
    }

    private sealed class FakeDevices : IDeviceService
    {
        public IReadOnlyList<InstalledApp> Installed { get; init; } = [];

        public Task<DeviceInfo> GetInfoAsync(string udid, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> TrustAsync(string udid, IProgress<DeviceTrust>? progress, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<InstalledApp>> GetUserAppsAsync(string udid, CancellationToken cancellationToken = default) => Task.FromResult(Installed);

        public Task LoadIconsAsync(string udid, IReadOnlyList<string> bundleIds, Action<string, byte[]> onIcon, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task InstallAsync(string udid, string ipaPath, IProgress<InstallProgress>? progress, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> UninstallAsync(string udid, string bundleId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeCatalog : IStorefrontCatalog
    {
        public IReadOnlySet<long> Available { get; init; } = new HashSet<long>();

        public Exception? Error { get; set; }

        public Task<IReadOnlySet<long>> GetAvailableAppIdsAsync(IEnumerable<long> appIds, string storefront, CancellationToken cancellationToken = default) =>
            Error is null ? Task.FromResult(Available) : Task.FromException<IReadOnlySet<long>>(Error);
    }
}
