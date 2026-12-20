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

    public string Detail
    {
        get
        {
            List<string> parts = [];
            if (!string.IsNullOrWhiteSpace(App.Developer) && App.Developer != App.Name)
                parts.Add(App.Developer);
            if (!string.IsNullOrWhiteSpace(App.Version))
                parts.Add(Loc.Format("App_Version", App.Version));
            if (Restore is not null)
                parts.Add($"ID {Restore.Owned.AppId}");
            if (!string.IsNullOrWhiteSpace(Account))
                parts.Add(Account);
            return string.Join("  ·  ", parts);
        }
    }

    public string SizeText => App.SizeBytes is { } size ? Format.Bytes(size) : "";

    public string Initial => string.IsNullOrEmpty(App.Name) ? "?" : App.Name[..1].ToUpperInvariant();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIcon), nameof(ShowInitial))]
    public partial byte[]? Icon { get; set; }

    public bool HasIcon => Icon is not null;

    public bool ShowInitial => Icon is null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AvailabilityText), nameof(HasAvailability))]
    public partial bool IsUnavailableInRussia { get; set; }

    public string AvailabilityText => IsUnavailableInRussia ? Loc.Get("Storefront_Unavailable") : "";

    public bool HasAvailability => IsUnavailableInRussia && Restore is null;

    /// <summary>Warning when the connected iPhone runs an iOS older than the app requires.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOsWarning))]
    public partial string? OsWarning { get; set; }

    public bool HasOsWarning => !string.IsNullOrEmpty(OsWarning);

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>False for apps this iPhone can't run: dimmed, without a checkmark.</summary>
    public bool IsSelectable { get; init; } = true;

    /// <summary>A short status line, such as "Already on iPhone".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCaption))]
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

    public bool Matches(string query) => Matches(query, ParseAppStoreId(query));

    internal bool Matches(string query, long? storeId) =>
        string.IsNullOrWhiteSpace(query)
        || App.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
        || (App.Developer?.Contains(query, StringComparison.CurrentCultureIgnoreCase) ?? false)
        || App.BundleId.Contains(query, StringComparison.OrdinalIgnoreCase)
        || (Account?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
        || (App.PurchaserAppleId?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
        || (Restore?.ServiceFamily?.Contains(query, StringComparison.CurrentCultureIgnoreCase) ?? false)
        || (Restore?.ServiceAlias?.Contains(query, StringComparison.CurrentCultureIgnoreCase) ?? false)
        || (Restore is not null && Restore.Owned.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase))
        || (storeId is { } appId && App.AppStoreId == appId);

    /// <summary>Accepts a numeric App Store ID or an apps.apple.com link, so users can paste either.</summary>
    internal static long? ParseAppStoreId(string query)
    {
        var text = query.Trim();
        if (long.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var direct) && direct > 0)
            return direct;
        if (!text.Contains("apple.com", StringComparison.OrdinalIgnoreCase) && !text.StartsWith("id", StringComparison.OrdinalIgnoreCase))
            return null;
        var match = System.Text.RegularExpressions.Regex.Match(text, @"id(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success && long.TryParse(match.Groups[1].Value, out var fromUrl) && fromUrl > 0 ? fromUrl : null;
    }
}
