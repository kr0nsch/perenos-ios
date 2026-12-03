using System.Globalization;
using System.Net;
using System.Text.Json;
using Perenos.Core.Catalog;

namespace Perenos.Core.Tests;

public sealed class RussianServiceCatalogTests
{
    [Fact]
    public void EmbeddedCatalogHasUniqueServicesIncludingClones()
    {
        var apps = RussianServiceCatalog.LoadDefault();
        using var source = ReadCatalogSource();
        var summary = source.RootElement.GetProperty("summary");

        Assert.Equal(summary.GetProperty("candidates").GetInt32(), apps.Count);
        Assert.Equal(summary.GetProperty("currentlyListedInRussia").GetInt32(), apps.Count(app => app.ListedInRussia));
        Assert.Equal(summary.GetProperty("notListedInRussia").GetInt32(), apps.Count(app => !app.ListedInRussia));
        Assert.Equal(apps.Count, apps.Select(app => app.AppId).Distinct().Count());
        Assert.All(apps, app =>
        {
            Assert.True(app.AppId > 0);
            Assert.False(string.IsNullOrWhiteSpace(app.Family));
            Assert.False(string.IsNullOrWhiteSpace(app.Category));
        });
        Assert.Contains(apps, app => app.ListedInRussia);
        var vkMusic = Assert.Single(apps, app => app.AppId == 1054372220);
        Assert.Equal("ВК Музыка", vkMusic.Family);
        Assert.Equal("VK Музыка", vkMusic.Alias);
        Assert.Equal("com.music.vk", vkMusic.BundleId);
        Assert.Equal("887160241", vkMusic.ExternalVersionId);
        Assert.False(vkMusic.ListedInRussia);

        var max = Assert.Single(apps, app => app.AppId == 6739530834);
        Assert.Equal("MAX", max.Family);
        Assert.Equal("МАКС", max.Alias);
        Assert.Equal("ru.oneme.app", max.BundleId);

        var domclick = Assert.Single(apps, app => app.AppId == 1143031400);
        Assert.Equal("ДомКлик", domclick.Family);
        Assert.Equal("Дом Клик", domclick.Alias);
        Assert.Equal("ru.domclick.mortgage", domclick.BundleId);

        var lukoil = Assert.Single(apps, app => app.AppId == 959900548);
        Assert.Equal("АЗС Лукойл", lukoil.Family);
        Assert.Equal("Lukoil", lukoil.Alias);
        Assert.Equal("eae.potemka.LUKOIL", lukoil.BundleId);

        var vtbAllSimple = Assert.Single(apps, app => app.AppId == 1673509494);
        Assert.Equal("ВТБ Онлайн", vtbAllSimple.Family);
        Assert.Equal("Всё просто", vtbAllSimple.Alias);
        Assert.Equal("com.bscmsc.vsepoluchitsy", vtbAllSimple.BundleId);

        Assert.Contains(apps, app => app.AppId == 1621707689 && app.Alias == "Прайм баланс Юником");
        Assert.Contains(apps, app => app.AppId == 6755773033 && app.Alias == "Алтай");
        Assert.Contains(apps, app => app.AppId == 6760753007 && app.Family == "ДомКлик");
        Assert.Contains(apps, app => app.AppId == 6812868768 && app.Family == "ВКонтакте" && !app.ListedInRussia);
        Assert.Contains(apps, app => app.AppId == 6801574428 && app.Family == "Во дворе" && !app.ListedInRussia);
        Assert.Contains(apps, app => app.AppId == 1612939275 && !app.ListedInRussia);
        Assert.Contains(apps, app => app.AppId == 1513171161 && !app.ListedInRussia);
        Assert.Contains(apps, app => app.AppId == 833449999 && !app.ListedInRussia);
    }

    [Fact]
    public async Task DownloadsMetadataAndKeepsLastValidSnapshotWhenTheServerResponseIsInvalid()
    {
        var directory = TestPaths.TempDirectory();
        try
        {
            var path = Path.Combine(directory, "catalog.json");
            using var seed = ReadCatalogSource();
            var seedDate = DateOnly.ParseExact(
                seed.RootElement.GetProperty("lastChecked").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var publishedDate = seedDate.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var handler = new CatalogHandler
            {
                Body = $$$"""
                    {"schemaVersion":1,"lastChecked":"{{{publishedDate}}}","apps":[
                      {"appId":123,"name":"Removed app","family":"Service","bundleId":"test.app",
                       "developer":"Publisher","version":"2.0","minimumOSVersion":"17.0","sizeBytes":123456,
                       "storefronts":{"ru":false}}]}
                    """,
            };
            using var client = new HttpClient(handler);
            var source = new RussianServiceCatalog(path, client);

            var app = Assert.Single(await source.GetAppsAsync());
            Assert.Equal(123, app.AppId);
            Assert.Equal("2.0", app.Version);
            Assert.Equal("17.0", app.MinimumOsVersion);
            Assert.Equal(123456, app.SizeBytes);
            Assert.False(app.ListedInRussia);
            Assert.Equal(app, Assert.Single(await source.GetAppsAsync()));
            Assert.Equal(1, handler.Requests);

            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-2));
            handler.Body = $$"""{"schemaVersion":1,"lastChecked":"{{publishedDate}}","apps":[null]}""";
            var restarted = new RussianServiceCatalog(path, client);
            Assert.Equal(app, Assert.Single(await restarted.GetAppsAsync()));
            Assert.Equal(2, handler.Requests);
            Assert.Contains("Removed app", File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task UsesEmbeddedCatalogWhenItHasNoCacheAndTheServerIsUnavailable()
    {
        var directory = TestPaths.TempDirectory();
        try
        {
            using var client = new HttpClient(new CatalogHandler { Status = HttpStatusCode.ServiceUnavailable });
            var apps = await new RussianServiceCatalog(Path.Combine(directory, "catalog.json"), client).GetAppsAsync();

            Assert.Contains(apps, app => app.AppId == 1054372220);
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static JsonDocument ReadCatalogSource() => JsonDocument.Parse(File.ReadAllText(
        Path.Combine(TestPaths.RepositoryRoot, "catalog", "russian-app-catalog.json")));

    private sealed class CatalogHandler : HttpMessageHandler
    {
        public string Body { get; set; } = "";
        public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body) });
        }
    }
}
