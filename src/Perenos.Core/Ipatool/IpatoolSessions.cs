using System.Security.Cryptography;
using System.Text;

namespace Perenos.Core.Ipatool;

/// <summary>Remembers where each Apple Account was authenticated, including the original shared home.</summary>
public sealed class IpatoolSessions(AppPaths paths, SettingsStore settings)
{
    private string _homeKey = SavedHomeKey(settings.Current, settings.Current.ActiveAccount);

    public string Home => _homeKey.Length == 0 ? paths.IpatoolHome : paths.AccountHome(_homeKey);

    public void PrepareLogin(string email)
    {
        var normalized = Normalize(email);
        _homeKey = settings.Current.AccountHomeKeys.TryGetValue(normalized, out var saved)
            ? saved
            : "account-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }

    public void SelectAccount(string email)
    {
        _homeKey = SavedHomeKey(settings.Current, email);
        settings.Current.ActiveAccount = email;
        settings.Save();
    }

    public void RememberAccount(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return;

        var current = settings.Current;
        var normalized = Normalize(email);
        var known = current.KnownAccounts.Contains(email, StringComparer.OrdinalIgnoreCase);
        if (known && Matches(current.ActiveAccount, email)
            && current.AccountHomeKeys.TryGetValue(normalized, out var previous) && previous == _homeKey)
            return;

        if (!known)
            current.KnownAccounts.Add(email);
        current.AccountHomeKeys[normalized] = _homeKey;
        current.ActiveAccount = email;
        settings.Save();
    }

    public async Task<IpatoolAccount?> RestoreAsync(Func<string, Task<IpatoolAccount?>> readAccount)
    {
        var active = settings.Current.ActiveAccount;
        var key = _homeKey;
        var account = await readAccount(Home);
        if (!SelectionIsCurrent(active, key))
            return null;
        if (account is not null && !string.IsNullOrWhiteSpace(account.Email)
            && (string.IsNullOrWhiteSpace(active) || Matches(active, account.Email)))
        {
            RememberAccount(account.Email);
            return account;
        }

        // Earlier versions recorded the email without recording that its session was in the primary home.
        // Verify ownership using a separate client before redirecting the active account to that home.
        if (key.Length == 0 || string.IsNullOrWhiteSpace(active)
            || settings.Current.AccountHomeKeys.ContainsKey(Normalize(active))
            || settings.Current.AccountHomeKeys.ContainsValue("")
            || !Directory.Exists(paths.IpatoolHome)
            || !Directory.EnumerateFileSystemEntries(paths.IpatoolHome).Any())
            return null;

        var original = await readAccount(paths.IpatoolHome);
        if (original is null || !Matches(active, original.Email) || !SelectionIsCurrent(active, key))
            return null;

        _homeKey = "";
        RememberAccount(original.Email);
        return original;
    }

    private bool SelectionIsCurrent(string email, string key) =>
        _homeKey == key && Matches(settings.Current.ActiveAccount, email);

    private static string SavedHomeKey(AppSettings settings, string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return "";
        return settings.AccountHomeKeys.GetValueOrDefault(Normalize(email))
            ?? settings.KnownAccounts.FirstOrDefault(account => Matches(account, email))
            ?? email.Trim();
    }

    private static bool Matches(string? first, string? second) =>
        string.Equals(first?.Trim(), second?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
