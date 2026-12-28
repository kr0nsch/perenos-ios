using Perenos.Core.Catalog;
using Perenos.Core.Devices;
using Perenos.Core.Ipatool;
using Perenos.Core.Storefront;

namespace Perenos.Core.Tests;

public sealed class RestorableAppScannerTests
{
    [Fact]
    public async Task IncludesAllPurchasesAndMarksAppsMissingFromTheStorefront()
    {
        var installed = new InstalledApp("app.two", "Installed name", "1.2", "Developer", 2, "external-2", "owner@example.com", "16.0", 123);
        var store = new FakeStore
        {
            Owned =
            [
                new OwnedApp(1, "app.one", "Listed", "1.0", null),
                new OwnedApp(2, "app.two", "Old history name", "1.0", null),
                new OwnedApp(3, "app.three", "Removed from device", "3.0", null),
            ],
        };
        var catalog = new FakeCatalog { Available = new HashSet<long> { 1 } };

        var result = await new RestorableAppScanner(store, catalog).ScanAsync([installed]);

        Assert.Equal([1L, 2L, 3L], result.Select(app => app.Owned.AppId));
        Assert.False(result[0].IsUnavailableInRussia);
        Assert.True(result[1].IsUnavailableInRussia);
        Assert.Same(installed, result[1].Installed);
        Assert.True(result[2].IsUnavailableInRussia);
        Assert.Null(result[2].Installed);
        Assert.Equal("Removed from device", result[2].ToInstalledApp().Name);
        Assert.Equal([1L, 2L, 3L], catalog.Requested);
    }

    [Fact]
    public async Task MatchesInstalledAppByBundleWhenItsStoreMetadataIsIncomplete()
    {
        var installed = new InstalledApp("app.one", "Installed", "2.0", null, null, null, null, null, null);
        var store = new FakeStore { Owned = [new OwnedApp(1, "app.one", "History", "1.0", null)] };

        var result = await new RestorableAppScanner(store, new FakeCatalog()).ScanAsync([installed]);

        var match = Assert.Single(result);
        Assert.Same(installed, match.Installed);
        Assert.Equal(1, match.ToInstalledApp().AppStoreId);
        Assert.Equal("id:1", match.ToInstalledApp().PackageKey);
    }

    [Fact]
    public async Task ReissuesWithTheSameBundleNeverBorrowAnotherStoreIdOrBuild()
    {
        var installed = new InstalledApp("app.bank", "Original", "2.0", null, 11, "100", null, null, null);
        var store = new FakeStore { Owned = [new OwnedApp(22, "app.bank", "Reissue", "3.0", null, "200")] };
        var services = new[] { new RussianServiceApp(33, "app.bank", "Catalog", "Bank", null, "other", null) };

        var result = await new RestorableAppScanner(store, new FakeCatalog(), services).ScanAsync([installed]);

        Assert.All(result, item => Assert.Null(item.Installed));
        Assert.Equal(["id:22", "id:33"], result.Select(item => item.ToInstalledApp().PackageKey));
        Assert.Equal("200", result[0].ToInstalledApp().LatestExternalVersionId);
        Assert.Null(result[1].ToInstalledApp().LatestExternalVersionId);
    }

    [Fact]
    public async Task EmptyBundleIsNeverUsedForFallbackMatching()
    {
        var installed = new InstalledApp("", "Other", "2", null, null, null, null, null, null);
        var store = new FakeStore { Owned = [new OwnedApp(34, "", "Unknown bundle", "1", null)] };
        var result = await new RestorableAppScanner(store, new FakeCatalog()).ScanAsync([installed]);
        Assert.Null(Assert.Single(result).Installed);
    }

    [Fact]
    public async Task AddsCatalogCandidatesWithoutDuplicatingPurchaseHistory()
    {
        var store = new FakeStore { Owned = [new OwnedApp(3, "app.three", "Owned", "1.0", null)] };
        var services = new[]
        {
            new Perenos.Core.Catalog.RussianServiceApp(3, "app.three", "Owned", "Family", null, "other", null),
            new Perenos.Core.Catalog.RussianServiceApp(1054372220, "", "ВК Музыка", "ВК Музыка", "VK Музыка", "music", null),
        };

        var result = await new RestorableAppScanner(store, new FakeCatalog(), services).ScanAsync([]);

        Assert.Equal(2, result.Count);
        Assert.Equal("Family", result[0].ServiceFamily);
        Assert.True(result[0].InPurchaseHistory);
        var candidate = result[1];
        Assert.Equal(1054372220, candidate.Owned.AppId);
        Assert.False(candidate.InPurchaseHistory);
        Assert.True(candidate.IsUnavailableInRussia);
        Assert.Equal("ВК Музыка", candidate.ServiceFamily);
    }

    [Fact]
    public async Task ListedCatalogCandidateIsNotMarkedUnavailable()
    {
        var services = new[]
        {
            new Perenos.Core.Catalog.RussianServiceApp(481627348, "ru.2gis.ios", "2ГИС", "2ГИС", null, "Сервисы", null, null, ListedInRussia: true),
        };

        var result = await new RestorableAppScanner(new FakeStore(), new FakeCatalog(), services).ScanAsync([]);

        var candidate = Assert.Single(result);
        Assert.False(candidate.InPurchaseHistory);
        Assert.False(candidate.IsUnavailableInRussia);
        Assert.Equal("2ГИС", candidate.ServiceFamily);
    }

    [Fact]
    public async Task EmptyHistoryStillListsCandidatesWithoutQueryingStorefront()
    {
        var catalog = new FakeCatalog();
        var services = new[]
        {
            new Perenos.Core.Catalog.RussianServiceApp(1054372220, "", "ВК Музыка", "ВК Музыка", "VK Музыка", "music", null),
        };

        var result = await new RestorableAppScanner(new FakeStore(), catalog, services).ScanAsync([]);

        var candidate = Assert.Single(result);
        Assert.False(candidate.InPurchaseHistory);
        Assert.Equal(1054372220, candidate.Owned.AppId);
        Assert.Equal(0, catalog.Calls);
    }

    [Fact]
    public async Task FailedStorefrontCheckKeepsPurchaseHistoryAndCatalogDownloadMetadata()
    {
        var store = new FakeStore { Owned = [new OwnedApp(3, "app.three", "Owned", "1.0", null)] };
        var services = new[]
        {
            new RussianServiceApp(7, "app.seven", "Candidate", "Service", null, "other", "Publisher",
                ExternalVersionId: "123", Version: "2.0", MinimumOsVersion: "17.0", SizeBytes: 123456),
        };
        var result = await new RestorableAppScanner(store, new FakeCatalog { Fail = true }, services).ScanAsync([]);

        var owned = Assert.Single(result, item => item.InPurchaseHistory);
        Assert.False(owned.IsUnavailableInRussia);
        var candidate = Assert.Single(result, item => !item.InPurchaseHistory);
        Assert.True(candidate.IsUnavailableInRussia);
        var app = candidate.ToInstalledApp();
        Assert.Equal(7, app.AppStoreId);
        Assert.Equal("Publisher", app.Developer);
        Assert.Equal("2.0", app.Version);
        Assert.Equal("17.0", app.MinimumOsVersion);
        Assert.Equal(123456, app.SizeBytes);
        Assert.Equal("123", app.LatestExternalVersionId);
    }

    [Fact]
    public async Task RejectedHistorySeparatesCatalogFromPurchasesAndDoesNotReportZeroPurchases()
    {
        var store = new FakeStore { Failure = IpatoolErrorKind.HistoryUnavailable };
        var storefront = new FakeCatalog();
        RussianServiceApp[] services =
        [
            new(1, "", "Candidate", "App", null, "other", null),
            new(2, "", "Listed", "Other", null, "other", null, ListedInRussia: true),
        ];
        int? count = null;
        var scanner = new RestorableAppScanner(store, storefront, services);

        var scan = await scanner.ScanWithStatusAsync([], historyLoaded: n => count = n);

        Assert.True(scan.HistoryUnavailable);
        Assert.False(scan.StorefrontCheckFailed);
        Assert.Null(count);
        Assert.Equal(0, storefront.Calls);
        Assert.All(scan.Apps, app => Assert.False(app.InPurchaseHistory));
        Assert.Equal(1, Assert.Single(scan.Apps, app => app.IsUnavailableInRussia).Owned.AppId);

        var empty = await new RestorableAppScanner(new FakeStore(), storefront, services)
            .ScanWithStatusAsync([], historyLoaded: n => count = n);
        Assert.False(empty.HistoryUnavailable);
        Assert.Equal(0, count);
    }

    [Theory]
    [InlineData("ru", true)]
    [InlineData("us", false)]
    public async Task RejectedHistoryWithNoApplicableCatalogStillReturnsTheOriginalErrorKind(string region, bool listed)
    {
        var store = new FakeStore { Failure = IpatoolErrorKind.HistoryUnavailable };
        var scanner = new RestorableAppScanner(store, new FakeCatalog(),
            [new RussianServiceApp(7, "", "App", "Service", null, "other", null, ListedInRussia: listed)]);
        var failure = await Assert.ThrowsAsync<IpatoolException>(() => scanner.ScanWithStatusAsync([], region));
        Assert.Equal(IpatoolErrorKind.HistoryUnavailable, failure.Kind);
    }

    [Fact]
    public async Task CanceledScanNeverSwitchesToCatalog()
    {
        var scanner = new RestorableAppScanner(new FakeStore { Failure = IpatoolErrorKind.HistoryUnavailable },
            new FakeCatalog(), [new RussianServiceApp(7, "", "App", "Service", null, "other", null)]);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            scanner.ScanWithStatusAsync([], cancellationToken: new CancellationToken(canceled: true)));
    }

    private sealed class FakeStore : IAppStoreClient
    {
        public IReadOnlyList<OwnedApp> Owned { get; init; } = [];
        public IpatoolErrorKind? Failure { get; init; }

        public bool IsAvailable => true;

        public Task<IpatoolAccount?> GetAccountAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<OwnedApp>> GetOwnedAppsAsync(CancellationToken cancellationToken = default) =>
            Failure is { } kind ? Task.FromException<IReadOnlyList<OwnedApp>>(new IpatoolException(kind, "unavailable"))
                : Task.FromResult(Owned);

        public Task<LoginResult> LoginAsync(string email, string password, string? authCode, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task SignOutAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<string> DownloadAsync(DownloadRequest request, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeCatalog : IStorefrontCatalog
    {
        public int Calls { get; private set; }

        public List<long> Requested { get; } = [];

        public IReadOnlySet<long> Available { get; init; } = new HashSet<long>();
        public bool Fail { get; init; }

        public Task<IReadOnlySet<long>> GetAvailableAppIdsAsync(IEnumerable<long> appIds, string storefront, CancellationToken cancellationToken = default)
        {
            Calls++;
            Requested.AddRange(appIds);
            if (Fail)
                throw new HttpRequestException("Storefront temporarily unavailable.");
            return Task.FromResult(Available);
        }
    }
}
