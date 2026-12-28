using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Perenos.Core.Tests;

[Collection("Environment")]
public class AppTests
{
    [Fact]
    public async Task MissingBundleIdCannotReadOrOverwriteASharedPlaceholder()
    {
        var folder = Directory.CreateTempSubdirectory("perenos-test-icons-");
        try
        {
            var placeholder = Path.Combine(folder.FullName, ".png");
            await File.WriteAllBytesAsync(placeholder, [1]);
            var cache = new Services.IconCache(folder.FullName);

            cache.Store("", [2]);
            cache.Store("   ", [3]);

            Assert.Null(await cache.GetAsync(""));
            Assert.Null(await cache.GetAsync("   "));
            Assert.Equal(new byte[] { 1 }, await File.ReadAllBytesAsync(placeholder));
            Assert.Single(folder.GetFiles());
            cache.Store("test.app", [4]);
            Assert.Equal(new byte[] { 4 }, await cache.GetAsync("test.app"));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void DiagnosticRedactionCoversCommonAccountAndCredentialFormats()
    {
        var message = """
            Operation failed for tester+alias@example.test
            --password "a private value" --auth-code 123456
            {"authCode":"654321","user":"demo@example.test"}
            Authorization: Bearer something-private
            /home/пользователь@пример.рф/accounts
            Connection timeout
            """;
        var safe = AppLog.Redact(message);
        Assert.DoesNotContain("@", safe);
        Assert.DoesNotContain("private", safe);
        Assert.DoesNotContain("123456", safe);
        Assert.DoesNotContain("654321", safe);
        Assert.Contains("Operation failed", safe);
        Assert.Contains("Connection timeout", safe);
    }

    [Fact]
    public void SettingsRoundTrip()
    {
        var dir = TestPaths.TempDirectory();
        try
        {
            var file = Path.Combine(dir, "settings.json");
            var store = new SettingsStore(file);
            store.Current.Language = "ru-RU";
            store.Current.VersionPolicy = VersionPolicy.SameAsSource;
            store.Current.KeepDownloads = false;
            store.Save();

            var reloaded = new SettingsStore(file).Current;

            Assert.Equal("ru-RU", reloaded.Language);
            Assert.Equal(VersionPolicy.SameAsSource, reloaded.VersionPolicy);
            Assert.False(reloaded.KeepDownloads);
            Assert.Contains("\"SameAsSource\"", File.ReadAllText(file));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void PartialSettingsKeepValidPreferencesAndRepairNullCollections()
    {
        var dir = TestPaths.TempDirectory();
        try
        {
            var file = Path.Combine(dir, "settings.json");
            File.WriteAllText(file, """
                {"KeepDownloads":false,"ActiveAccount":null,"KnownAccounts":[null," ", "user@example.com","USER@example.com"],
                 "AccountHomeKeys":null, "Language":"bad/culture", "Theme":123, "VersionPolicy":456,
                 "DownloadDirectory":"a\u0000b"}
                """);
            var settings = new SettingsStore(file).Current;
            Assert.False(settings.KeepDownloads);
            Assert.Equal("", settings.ActiveAccount);
            Assert.Equal(["user@example.com"], settings.KnownAccounts);
            Assert.Empty(settings.AccountHomeKeys);
            Assert.Equal("", settings.Language);
            Assert.Equal(ThemePreference.System, settings.Theme);
            Assert.Equal(VersionPolicy.Latest, settings.VersionPolicy);
            Assert.Null(settings.DownloadDirectory);
            var paths = new AppPaths(dir, true, dir, dir);
            foreach (var key in new[] { ".", "..", "..." })
                Assert.Equal(Path.Combine(dir, "accounts"), Path.GetDirectoryName(Path.GetFullPath(paths.AccountHome(key))));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void CorruptSettingsFallBackToDefaults()
    {
        var dir = TestPaths.TempDirectory();
        try
        {
            var file = Path.Combine(dir, "settings.json");
            File.WriteAllText(file, "{ this is not json");

            var settings = new SettingsStore(file).Current;

            Assert.True(settings.AcquireFreeLicenses);
            Assert.Equal(VersionPolicy.Latest, settings.VersionPolicy);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void SaveFailureKeepsPreviousFileAndDoesNotThrow()
    {
        var dir = TestPaths.TempDirectory();
        try
        {
            var file = Path.Combine(dir, "settings.json");
            var store = new SettingsStore(file);
            store.Current.Language = "ru-RU";
            store.Save();
            var saved = File.ReadAllText(file);

            // A directory where the temp file belongs makes every write fail deterministically.
            Directory.CreateDirectory(file + ".tmp");
            store.Current.Language = "en-US";
            store.Save();

            Assert.Equal(saved, File.ReadAllText(file));
            Assert.Equal("en-US", store.Current.Language);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void SaveFailureWithoutPreviousFileLeavesNothing()
    {
        var dir = TestPaths.TempDirectory();
        try
        {
            var file = Path.Combine(dir, "settings.json");
            var store = new SettingsStore(file);
            Directory.CreateDirectory(file + ".tmp");

            store.Save();

            Assert.False(File.Exists(file));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void PortableMarkerKeepsDataNextToApp()
    {
        var dir = TestPaths.TempDirectory();
        try
        {
            Assert.False(AppPaths.Detect(dir).IsPortable);

            File.WriteAllText(Path.Combine(dir, AppPaths.PortableMarkerFileName), "");
            var paths = AppPaths.Detect(dir);

            Assert.True(paths.IsPortable);
            Assert.Equal(Path.Combine(dir, "Data"), paths.DataDirectory);
            Assert.StartsWith(paths.DataDirectory, paths.IpatoolHome);
            Assert.StartsWith(paths.DataDirectory, paths.DefaultDownloadDirectory);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void PreviousDataFolderMovesWithoutChangingItsFiles()
    {
        var root = TestPaths.TempDirectory();
        try
        {
            var legacy = Path.Combine(root, "old");
            var current = Path.Combine(root, "new");
            Directory.CreateDirectory(Path.Combine(legacy, ".ipatool"));
            File.WriteAllText(Path.Combine(legacy, ".ipatool", "account"), "encrypted session");

            AppPaths.MigrateDirectory(legacy, current);

            Assert.False(Directory.Exists(legacy));
            Assert.Equal("encrypted session", File.ReadAllText(Path.Combine(current, ".ipatool", "account")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void PreviousDataMergeNeverOverwritesCurrentFiles()
    {
        var root = TestPaths.TempDirectory();
        try
        {
            var legacy = Path.Combine(root, "old");
            var current = Path.Combine(root, "new");
            Directory.CreateDirectory(legacy);
            Directory.CreateDirectory(current);
            File.WriteAllText(Path.Combine(legacy, "settings.json"), "old settings");
            File.WriteAllText(Path.Combine(current, "settings.json"), "current settings");
            File.WriteAllText(Path.Combine(legacy, "library.ipa"), "saved app");

            AppPaths.MigrateDirectory(legacy, current);

            Assert.Equal("current settings", File.ReadAllText(Path.Combine(current, "settings.json")));
            Assert.Equal("saved app", File.ReadAllText(Path.Combine(current, "library.ipa")));
            Assert.Equal("old settings", File.ReadAllText(Path.Combine(legacy, "settings.json")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void DefaultLibraryMovesAndSettingsUseTheNewPath()
    {
        var root = TestPaths.TempDirectory();
        try
        {
            var legacyData = Path.Combine(root, "legacy-data");
            var legacyDownloads = Path.Combine(root, "legacy-downloads");
            var currentData = Path.Combine(root, "current-data");
            var currentDownloads = Path.Combine(root, "current-downloads");
            Directory.CreateDirectory(legacyData);
            Directory.CreateDirectory(legacyDownloads);
            File.WriteAllText(Path.Combine(legacyDownloads, "Owned.ipa"), "licensed app");
            var legacySettings = new SettingsStore(Path.Combine(legacyData, "settings.json"));
            legacySettings.Current.DownloadDirectory = legacyDownloads;
            legacySettings.Save();
            var paths = new AppPaths(root, false, currentData, currentDownloads, legacyData, legacyDownloads);
            paths.EnsureCreated();
            var settings = new SettingsStore(paths.SettingsFile);

            paths.MigrateLegacyDownloadDirectory(settings);

            Assert.Equal(currentDownloads, settings.Current.DownloadDirectory);
            Assert.Equal("licensed app", File.ReadAllText(Path.Combine(currentDownloads, "Owned.ipa")));
            Assert.Equal(currentDownloads, new SettingsStore(paths.SettingsFile).Current.DownloadDirectory);
            Assert.Empty(paths.MigrationWarnings);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void CustomLibraryPathIsNotMoved()
    {
        var root = TestPaths.TempDirectory();
        try
        {
            var custom = Path.Combine(root, "custom-library");
            var currentDownloads = Path.Combine(root, "current-downloads");
            var currentData = Path.Combine(root, "current-data");
            Directory.CreateDirectory(custom);
            var settings = new SettingsStore(Path.Combine(currentData, "settings.json"));
            settings.Current.DownloadDirectory = custom;
            var paths = new AppPaths(root, false, currentData, currentDownloads, Path.Combine(root, "legacy-data"), Path.Combine(root, "legacy-downloads"));

            paths.MigrateLegacyDownloadDirectory(settings);

            Assert.Equal(custom, settings.Current.DownloadDirectory);
            Assert.False(Directory.Exists(currentDownloads));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }


    /// <summary>Every UI string must exist in every language with the same placeholders.</summary>
    [Fact]
    public void TranslationsMatchEnglish()
    {
        var strings = Path.Combine(TestPaths.RepositoryRoot, "src", "Perenos.Presentation", "Strings");
        var english = Load(Path.Combine(strings, "Resources.resx"));
        foreach (var path in Directory.GetFiles(strings, "Resources.*.resx"))
        {
            var other = Load(path);
            Assert.Empty(english.Keys.Except(other.Keys));
            Assert.Empty(other.Keys.Except(english.Keys));
            foreach (var (key, value) in english)
                Assert.True(Placeholders(value).SetEquals(Placeholders(other[key])), $"{Path.GetFileName(path)}: placeholders differ for {key}");
        }
    }

    private static Dictionary<string, string> Load(string path) =>
        XDocument.Load(path).Root!.Elements("data").ToDictionary(e => (string)e.Attribute("name")!, e => (string)e.Element("value")!);

    private static HashSet<string> Placeholders(string text) => [.. Regex.Matches(text, @"\{\d+\}").Select(m => m.Value)];
}
