using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perenos.Core.Devices;
using Perenos.Core.Ipatool;
using Perenos.Core.Library;
using Perenos.Core.Storefront;
using Perenos.Services;

namespace Perenos.ViewModels;

public sealed partial class AppItemViewModel(InstalledApp app, SavedApp? saved = null) : ObservableObject
{
    public InstalledApp App { get; private set; } = app;
    private readonly string? _defaultVersionId = app.LatestExternalVersionId;
    private AppVersionInfo? _pinned;

    public string? TargetOsVersion { get; init; }

    public bool CanChooseVersion => IsSelectable && Saved is null && App.AppStoreId is > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasVersionMessage))]
    public partial string? VersionMessage { get; set; }

    public bool HasVersionMessage => !string.IsNullOrEmpty(VersionMessage);

    /// <summary>Available builds, loaded on demand for the version picker.</summary>
    public System.Collections.ObjectModel.ObservableCollection<AppVersionInfo> Versions { get; } = [];

    [ObservableProperty]
    public partial string VersionProgress { get; set; } = "";

    [ObservableProperty]
    public partial bool IsLoadingVersions { get; set; }

    /// <summary>Two-way bound to the picker flyout; closing the picker cancels a running load.</summary>
    [ObservableProperty]
    public partial bool IsVersionsOpen { get; set; }

    // Two App Store builds can share the same marketing version.
    public string? PinnedVersionId => _pinned?.ExternalVersionId;

    public string PinnedText => _pinned switch
    {
        null => "",
        { DisplayVersion: { Length: > 0 } version } when version != _pinned.ExternalVersionId =>
            Loc.Format("Restore_VersionPinned", version, _pinned.ExternalVersionId),
        _ => Loc.Format("Restore_BuildPinned", _pinned.ExternalVersionId),
    };

    public bool HasPinned => _pinned is not null;

    [RelayCommand]
    private void PinVersion(AppVersionInfo info)
    {
        _pinned = info;
        App = App with { LatestExternalVersionId = info.ExternalVersionId };
        UpdateOsWarning();
        IsVersionsOpen = false;
        OnPropertyChanged((string?)null);
    }

    [RelayCommand]
    private void UnpinVersion()
    {
        _pinned = null;
        App = App with { LatestExternalVersionId = _defaultVersionId };
        UpdateOsWarning();
        IsVersionsOpen = false;
        OnPropertyChanged((string?)null);
    }

    internal readonly record struct Choice(bool Selected, AppVersionInfo? Pinned);

    internal Choice SnapshotChoice() => new(IsSelected, _pinned);

    internal void RestoreChoice(Choice previous)
    {
        if (!IsSelectable)
            return;
        IsSelected = previous.Selected;
        if (CanChooseVersion && previous.Pinned is { } pinned)
            PinVersion(pinned);
    }

    public void UpdateOsWarning()
    {
        if (TargetOsVersion is null)
            return;
        var minimum = _pinned is null ? App.MinimumOsVersion : _pinned.MinimumOsVersion;
        OsWarning = OsCompatibility.RequiresNewerOs(minimum, TargetOsVersion) ? Loc.Format("Restore_MinOs", minimum) : null;
    }

    /// <summary>The file to install from, for apps saved on this PC.</summary>
    public SavedApp? Saved { get; } = saved;

    public RestorableApp? Restore { get; init; }

    public string Name => App.Name;

    public string? RelatedService
    {
        get
        {
            if (Service is not { Alias: { Length: > 0 } alias } entry)
                return null;

            // Multiple reissues can have the same short Home Screen name (e.g. «Онлайн»).
            var family = Name.Contains(entry.Family, StringComparison.OrdinalIgnoreCase) ? null : entry.Family;
            if (Name.Contains(alias, StringComparison.OrdinalIgnoreCase))
                return family;
            return family is null ? alias : $"{alias}  ·  {family}";
        }
    }

    public string Detail
    {
        get
        {
            List<string> parts = [];
            if (RelatedService is { } family)
                parts.Add(family);
            if (Restore is not null)
                parts.Add($"ID {Restore.Owned.AppId}");
            if (!string.IsNullOrWhiteSpace(App.Developer) && App.Developer != App.Name)
                parts.Add(App.Developer);
            if (!string.IsNullOrWhiteSpace(App.Version))
                parts.Add(Loc.Format("App_Version", App.Version));
            if (!string.IsNullOrWhiteSpace(Account))
                parts.Add(Account);
            return string.Join("  ·  ", parts);
        }
    }

    public bool HasRestoreSource => Restore is not null;

    public bool IsPurchase => Restore?.InPurchaseHistory == true;

    public string RestoreSource => Loc.Get(IsPurchase ? "Review_Purchases" : "Review_Catalog");

    public string RowStatus => Restore switch
    {
        { Installed.IsOffloaded: true } => Loc.Get("Apps_Offloaded"),
        { Installed: not null } => Loc.Get("Apps_Installed"),
        null => Caption ?? "",
        _ => "",
    };

    public bool ShowStatus => RowStatus.Length > 0;

    public string RowDescription => string.Join(". ", new[] { Detail, Caption, AvailabilityText, OsWarning, PinnedText, SizeText }
        .Where(value => !string.IsNullOrWhiteSpace(value)));

    public string VersionTitle => RelatedService is { } service ? $"{Name}  ·  {service}" : Name;

    public string VersionAction => Loc.Format("Apps_VersionAction", VersionTitle);

    public string SizeText => App.SizeBytes is { } size ? Format.Bytes(size) : "";

    public string Initial => string.IsNullOrEmpty(App.Name) ? "?" : System.Globalization.StringInfo.GetNextTextElement(App.Name).ToUpperInvariant();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIcon), nameof(ShowInitial))]
    public partial byte[]? Icon { get; set; }

    public bool HasIcon => Icon is not null;

    public bool ShowInitial => Icon is null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AvailabilityText), nameof(HasAvailability), nameof(RowDescription))]
    public partial bool IsUnavailableInRussia { get; set; }

    public string AvailabilityText => IsUnavailableInRussia ? Loc.Get("Storefront_Unavailable") : "";

    public bool HasAvailability => IsUnavailableInRussia && Restore is null;

    /// <summary>Warning when the connected iPhone runs an iOS older than the app requires.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOsWarning), nameof(RowDescription))]
    public partial string? OsWarning { get; set; }

    public bool HasOsWarning => !string.IsNullOrEmpty(OsWarning);

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>False for apps this iPhone can't run: dimmed, without a checkmark.</summary>
    public bool IsSelectable { get; init; } = true;

    /// <summary>A short status line, such as "Already on iPhone".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCaption), nameof(RowStatus), nameof(ShowStatus), nameof(RowDescription))]
    public partial string? Caption { get; set; }

    public bool HasCaption => !string.IsNullOrEmpty(Caption);

    /// <summary>Blue for good news ("Updates 1.0 → 1.1"), gray otherwise.</summary>
    public bool CaptionIsAccent { get; init; }

    /// <summary>Apple Account shown on each row when saved apps come from more than one account.</summary>
    public string? Account { get; init; }

    /// <summary>Header drawn above the first row of the "can't install" group.</summary>
    public string SectionHeader { get; init; } = "";

    [ObservableProperty]
    public partial bool ShowSectionHeader { get; set; }

    /// <summary>Hidden for the first row of a group, as in iOS inset lists.</summary>
    [ObservableProperty]
    public partial bool ShowSeparator { get; set; }

    public void RefreshLocalization()
    {
        UpdateOsWarning();
        if (Restore is not null)
            Caption = Loc.Get(!Restore.InPurchaseHistory ? "Restore_CatalogCandidate"
                : Restore.Installed?.IsOffloaded == true ? "Restore_Offloaded"
                : Restore.Installed is null ? "Restore_Reinstall" : "Restore_Update");
        OnPropertyChanged((string?)null);
    }

    public override string ToString() => HasCaption ? $"{Name}, {Detail}, {Caption}" : $"{Name}, {Detail}";

    // These fields are fixed for the lifetime of a row. Pinning a build changes only its version.
    private string? _searchIndex;

    internal Perenos.Core.Catalog.RussianServiceApp? Service => Restore?.CatalogEntry
        ?? ServiceNameIndex.Default.Find(App.AppStoreId);

    public bool Matches(string query) => CreateMatcher(query)(this);

    internal bool Matches(string query, long? storeId) =>
        PrepareSearch(query, storeId, null, ServiceNameIndex.Default).Matches(this);

    internal static Func<AppItemViewModel, bool> CreateMatcher(string query, IReadOnlyList<AppItemViewModel>? all = null)
    {
        var index = all is null ? ServiceNameIndex.Default : ServiceNameIndex.For(
            all.Select(a => a.Restore?.CatalogEntry).OfType<Perenos.Core.Catalog.RussianServiceApp>());
        return PrepareSearch(query, ParseAppStoreId(query), all, index).Matches;
    }

    internal sealed record Search(Func<AppItemViewModel, bool> Matches, string? Family, string Key)
    {
        public bool InFamily(AppItemViewModel item) => Family is not null &&
            string.Equals(item.Service?.Family, Family, StringComparison.OrdinalIgnoreCase);

        public int Priority(AppItemViewModel item)
        {
            if (Family is null) return 0;
            if (!InFamily(item)) return 4;
            var alias = item.Service?.Alias;
            if (ServiceNameIndex.Key(item.Name) == Key || alias is not null && ServiceNameIndex.Key(alias) == Key)
                return 0;
            if (item.Restore?.InPurchaseHistory == true || string.IsNullOrEmpty(alias)) return 1;
            return Family == "СберБанк Онлайн" && alias is "СБОЛ" or "SBOL" ? 2 : 3;
        }
    }

    // Expand only complete family and alias names. Never infer ownership or change the selected package.
    internal static Search PrepareSearch(string query, long? storeId, IReadOnlyList<AppItemViewModel>? all, ServiceNameIndex index)
    {
        var text = query.Trim();
        if (text.Length == 0) return new(static _ => true, null, "");
        if (storeId is { } id) return new(item => item.App.AppStoreId == id, null, "");
        if (text.Contains('.') && all?.Any(i => i.App.BundleId.Equals(text, StringComparison.OrdinalIgnoreCase)) == true)
            return new(item => item.App.BundleId.Equals(text, StringComparison.OrdinalIgnoreCase), null, "");

        Search Build(string term)
        {
            var words = SearchWords(term);
            var key = ServiceNameIndex.Key(term);
            var family = term.IndexOfAny(['@', '/']) < 0 ? index.Resolve(key) : null;
            var bankBrand = key is "тбанк" or "tbank" or "tбанк" or "тbank";
            bool Match(AppItemViewModel item)
            {
                if (family is not null && string.Equals(item.Service?.Family, family, StringComparison.OrdinalIgnoreCase))
                    return true;
                // Short brands must not match «доставка», «Рокетбанк» or a stray «т» and «банк».
                if (bankBrand || key is "вк" or "vk")
                    return IsBrand(item.Name) || IsBrand(item.Service?.Alias) || IsBrand(item.Service?.Family);
                return item.App.BundleId.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (item.Account?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (item.App.PurchaserAppleId?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                    || item.ContainsWords(words);
            }

            bool IsBrand(string? name) => name is not null &&
                (bankBrand ? BankName().IsMatch(name) :
                name.StartsWith("ВКонтакте", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith(key, StringComparison.OrdinalIgnoreCase) && (name.Length == key.Length || !char.IsLetterOrDigit(name[key.Length])));
            return new(Match, family, key);
        }

        var direct = Build(text);
        if (SwapKeyboardLayout(text) is not { } alternative || all?.Any(direct.Matches) == true)
            return direct;
        var fallback = Build(alternative);
        return all is null ? new(item => direct.Matches(item) || fallback.Matches(item), null, "") : fallback;
    }

    [GeneratedRegex(@"(?<![\p{L}\d])[тt][\p{Pd}\s]*(банк|bank)(?![\p{L}\d])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BankName();

    private bool ContainsWords(string[] words)
    {
        if (words.Length == 0)
            return false;
        var index = _searchIndex ??= BuildSearchIndex();
        foreach (var word in words)
            if (!index.Contains(word, StringComparison.Ordinal))
                return false;
        return true;
    }

    private string BuildSearchIndex()
    {
        var index = new System.Text.StringBuilder();
        void Add(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return;
            // Keep field boundaries, but allow a compound name with or without a space or dash.
            if (index.Length != 0)
                index.Append('\0');
            foreach (var c in value)
                if (!IsSeparator(c))
                    index.Append(Fold(c));
        }

        Add(Name);
        Add(App.Developer);
        if (Service is { } service)
        {
            Add(service.Family);
            Add(service.Alias);
        }
        if (Restore is { } restore)
        {
            if (restore.Owned.Name != Name)
                Add(restore.Owned.Name);
            if (restore.CatalogEntry?.Developer != App.Developer)
                Add(restore.CatalogEntry?.Developer);
        }
        return index.ToString();
    }

    internal static bool IsSeparator(char c) => char.IsWhiteSpace(c)
        || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.DashPunctuation;

    private static char Fold(char c) => c is 'ё' or 'Ё' ? 'е' : char.ToLowerInvariant(c);

    private static string[] SearchWords(string text) => string.Create(text.Length, text, static (buffer, source) =>
    {
        for (var i = 0; i < source.Length; i++)
            buffer[i] = IsSeparator(source[i]) ? ' ' : Fold(source[i]);
    }).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static string? SwapKeyboardLayout(string text)
    {
        // Only try a single alphabet on a short, unstructured search. Never rewrite an account or URL.
        if (text.Length is < 3 or > 128 || text.AsSpan().IndexOfAny("@./:") >= 0)
            return null;

        const string english = "`qwertyuiop[]asdfghjkl;'zxcvbnm,.";
        const string russian = "ёйцукенгшщзхъфывапролджэячсмитьбю";
        var toEnglish = text.Any(c => c is >= 'А' and <= 'я' or 'ё' or 'Ё');
        var (from, to) = toEnglish ? (russian, english) : (english, russian);
        Span<char> buffer = stackalloc char[text.Length];
        var letters = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (IsSeparator(c) || char.IsDigit(c))
            {
                buffer[i] = c;
                continue;
            }
            var key = from.IndexOf(char.ToLowerInvariant(c));
            if (key < 0)
                return null;
            if (char.IsLetter(c))
                letters++;
            buffer[i] = to[key];
        }
        return letters >= 3 ? new string(buffer) : null;
    }

    /// <summary>Accepts a numeric App Store ID or an apps.apple.com link, so users can paste either.</summary>
    internal static long? ParseAppStoreId(string query)
    {
        var text = query.Trim();
        if (long.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var direct) && direct > 0)
            return direct;
        if (!text.Contains("apple.com", StringComparison.OrdinalIgnoreCase) && !text.StartsWith("id", StringComparison.OrdinalIgnoreCase))
            return null;
        var match = Regex.Match(text, @"id(\d+)", RegexOptions.IgnoreCase);
        return match.Success && long.TryParse(match.Groups[1].Value, out var fromUrl) && fromUrl > 0 ? fromUrl : null;
    }
}
