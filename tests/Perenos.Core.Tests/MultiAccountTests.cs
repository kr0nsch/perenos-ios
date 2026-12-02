using Perenos.Core;
using Perenos.Core.Ipatool;

namespace Perenos.Core.Tests;

public class MultiAccountTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"perenos-accounts-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, true);
    }

    [Fact]
    public void AccountHomeIsIsolatedAndSanitized()
    {
        var paths = new AppPaths(_dir, true, _dir, Path.Combine(_dir, "Downloads"));
        var home = paths.AccountHome("User@Example.com");
        Assert.StartsWith(Path.Combine(_dir, "accounts"), home);
        Assert.NotEqual(paths.IpatoolHome, home);
        Assert.DoesNotContain(Path.DirectorySeparatorChar, Path.GetFileName(home));
        Assert.Equal(home, paths.AccountHome("User@Example.com"));
        Assert.NotEqual(home, paths.AccountHome("other@example.com"));
    }

    [Fact]
    public void SettingsRoundTripKnownAndActiveAccounts()
    {
        Directory.CreateDirectory(_dir);
        var file = Path.Combine(_dir, "settings.json");
        var store = new SettingsStore(file);
        store.Current.KnownAccounts.Add("a@example.com");
        store.Current.KnownAccounts.Add("b@example.com");
        store.Current.ActiveAccount = "b@example.com";
        store.Save();

        var reloaded = new SettingsStore(file);
        Assert.Equal(new[] { "a@example.com", "b@example.com" }, reloaded.Current.KnownAccounts);
        Assert.Equal("b@example.com", reloaded.Current.ActiveAccount);
    }

    [Fact]
    public async Task FirstLoginReopensTheActualHomeAfterRestartEvenWhenAppleReturnsADifferentAddress()
    {
        var paths = CreatePaths();
        var store = new SettingsStore(paths.SettingsFile);
        var session = new IpatoolSessions(paths, store);
        session.PrepareLogin("Alias@example.com");
        var loginHome = session.Home;
        session.PrepareLogin("alias@example.com");
        Assert.Equal(loginHome, session.Home);
        session.RememberAccount("Owner@example.com");

        var restarted = new IpatoolSessions(paths, new SettingsStore(paths.SettingsFile));
        Assert.Equal(loginHome, restarted.Home);
        var account = new IpatoolAccount("owner@example.com", "Owner");
        Assert.Equal(account, await restarted.RestoreAsync(path =>
            Task.FromResult(path == loginHome ? account : null)));
    }

    [Fact]
    public async Task LegacyPrimarySessionIsRecoveredOnlyForItsOwnerAndSurvivesAccountSwitching()
    {
        var paths = CreatePaths();
        Directory.CreateDirectory(paths.IpatoolHome);
        File.WriteAllText(Path.Combine(paths.IpatoolHome, "existing-state"), "fixture");
        var store = new SettingsStore(paths.SettingsFile);
        store.Current.ActiveAccount = "other@example.com";
        store.Current.KnownAccounts.AddRange(["Owner@example.com", "other@example.com"]);
        store.Save();

        var owner = new IpatoolAccount("owner@example.com", "Owner");
        var read = (string home) => Task.FromResult(home == paths.IpatoolHome ? owner : null);
        var session = new IpatoolSessions(paths, store);
        Assert.Null(await session.RestoreAsync(read));
        Assert.Equal(paths.AccountHome("other@example.com"), session.Home);
        Assert.Empty(store.Current.AccountHomeKeys);

        session.SelectAccount("Owner@example.com");
        Assert.Equal(owner, await session.RestoreAsync(read));
        Assert.Equal(paths.IpatoolHome, session.Home);

        var restarted = new IpatoolSessions(paths, new SettingsStore(paths.SettingsFile));
        Assert.Equal(paths.IpatoolHome, restarted.Home);
        restarted.SelectAccount("other@example.com");
        Assert.Null(await restarted.RestoreAsync(read));
        Assert.Equal(paths.AccountHome("other@example.com"), restarted.Home);
        restarted.SelectAccount("owner@example.com");
        Assert.Equal(paths.IpatoolHome, restarted.Home);
    }

    [Fact]
    public void NewAccountHomesAvoidCollidingWithHistoricallySanitizedNames()
    {
        var paths = CreatePaths();
        var session = new IpatoolSessions(paths, new SettingsStore(paths.SettingsFile));
        session.PrepareLogin("owner+test@example.com");
        var first = session.Home;
        session.PrepareLogin("owner_test@example.com");
        Assert.NotEqual(first, session.Home);
        Assert.StartsWith(Path.Combine(_dir, "accounts"), session.Home);
    }

    private AppPaths CreatePaths() => new(_dir, true, _dir, Path.Combine(_dir, "Downloads"));
}
