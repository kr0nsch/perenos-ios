using System.ComponentModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perenos.Core;
using Perenos.Core.Devices;
using Perenos.Core.Ipatool;
using Perenos.Core.Storefront;
using Perenos.Services;

namespace Perenos.ViewModels;

public enum RestoreFilter { All, Purchases, Catalog, Selected }

/// <summary>Restores purchased apps and catalog candidates missing from the Russian storefront.</summary>
public sealed partial class RestoreAppsViewModel(
    IDeviceService devices,
    RestorableAppScanner scanner,
    IconCache icons,
    IUiDispatcher dispatcher) : AppListViewModel
{
    private CancellationTokenSource? _loading;
    private CancellationTokenSource? _versions;
    private sealed record VersionList(AppItemViewModel Item, string[] Ids, long LoadedAt);
    private VersionList? _recentVersions;

    public string? LoadedFromUdid { get; private set; }

    public bool NeedsSignIn { get; private set; }

    private bool _storefrontCheckFailed;
    private bool _historyUnavailable;
    private bool MissingPurchases => _historyUnavailable && ShowPurchases;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAll), nameof(ShowPurchases), nameof(ShowCatalog), nameof(ShowSelected))]
    public partial RestoreFilter Filter { get; set; }

    protected override bool PrioritizePurchases => ShowAll || ShowSelected;

    public bool ShowAll => Filter == RestoreFilter.All;
    public bool ShowPurchases => Filter == RestoreFilter.Purchases;
    public bool ShowCatalog => Filter == RestoreFilter.Catalog;
    public bool ShowSelected => Filter == RestoreFilter.Selected;

    private int _matches, _purchases;

    public string AllText => Loc.Format("Restore_FilterAll", _matches);
    public string PurchasesText => Loc.Format("Restore_FilterPurchases", _historyUnavailable ? "—" : _purchases);
    public string CatalogText => Loc.Format("Restore_FilterCatalog", _matches - _purchases);

    protected override void UpdateSearchCounts(IReadOnlyList<AppItemViewModel> matches)
    {
        _matches = matches.Count;
        _purchases = matches.Count(a => a.Restore?.InPurchaseHistory == true);
        OnPropertyChanged(nameof(AllText));
        OnPropertyChanged(nameof(PurchasesText));
        OnPropertyChanged(nameof(CatalogText));
    }

    private bool Elsewhere => HasQuery && !ShowAll && _matches > 0;

    public override string EmptyHeading => MissingPurchases ? Loc.Get("Restore_PurchasesUnavailable")
        : !HasQuery ? Loc.Get(ShowSelected ? "Search_NoneMarked" : "Search_EmptySection")
        : !Elsewhere ? Loc.Get("Apps_NoMatches")
        : Loc.Get(ShowPurchases ? "Search_NotPurchased" : ShowCatalog ? "Search_NotCatalog" : "Search_NotHere");

    public override string EmptyHint => MissingPurchases ? Loc.Get("Restore_HistoryRetry")
        : Elsewhere ? Loc.Format(ShowPurchases ? "Search_InCatalog" : ShowCatalog ? "Search_InPurchases" : "Search_Elsewhere", _matches)
        : !HasQuery ? Loc.Get(ShowSelected ? "Search_MarkHint" : "Search_ChangeSection")
        : base.EmptyHint;

    public override string EmptyAction => MissingPurchases ? Loc.Get("Search_ToCatalog")
        : Elsewhere ? Loc.Get(ShowPurchases ? "Search_ToCatalog" : ShowCatalog ? "Search_ToPurchases" : "Search_ShowMatches")
        : HasQuery ? base.EmptyAction : Loc.Get("Restore_ClearFilters");

    protected override void RecoverSearch()
    {
        if (MissingPurchases || Elsewhere)
            Filter = ShowPurchases ? RestoreFilter.Catalog : ShowCatalog ? RestoreFilter.Purchases : RestoreFilter.All;
        else if (!HasQuery) Filter = RestoreFilter.All;
        else base.RecoverSearch();
    }

    public string SelectedText => Loc.Format("Restore_FilterSelected", SelectedCount);
    public int SelectedCatalogCount => All.Count(a => a.IsSelected && a.Restore?.InPurchaseHistory == false);

    [RelayCommand]
    private void SetFilter(RestoreFilter value) => Filter = value;

    partial void OnFilterChanged(RestoreFilter oldValue, RestoreFilter newValue)
    {
        if (oldValue == RestoreFilter.Selected || newValue == RestoreFilter.Selected)
            ApplySelectionFilter(newValue == RestoreFilter.Selected);
        else
            ApplyFilter();
    }

    protected override bool InFilter(AppItemViewModel item) => Filter switch
    {
        RestoreFilter.Purchases => item.Restore?.InPurchaseHistory == true,
        RestoreFilter.Catalog => item.Restore?.InPurchaseHistory == false,
        RestoreFilter.Selected => item.IsSelected,
        _ => true,
    };

    protected override void UpdateSelection()
    {
        base.UpdateSelection();
        OnPropertyChanged(nameof(SelectedText));
        if (ShowSelected)
            ApplyFilter();
    }

    private string StatusNote => _historyUnavailable ? Loc.Get("Restore_HistoryCatalogOnly")
        : _storefrontCheckFailed ? Loc.Get("Restore_PartialResults") : "";

    public override void RefreshLocalization()
    {
        Footnote = StatusNote;
        base.RefreshLocalization();
    }

    private int? _historyCount;
    private bool _readingDevice;

    public override string LoadingText => _readingDevice ? Loc.Get("Ux_ReadingDevice")
        : _historyCount is int count ? Loc.Format("Ux_Storefront", count)
        : Loc.Get("Ux_ReadingHistory");

    public override string EmptyText => Loc.Get("Restore_Empty");

    public IReadOnlyList<InstalledApp> SelectedApps => All.Where(app => app.IsSelected).Select(app => app.App).ToList();

    public async Task LoadAsync(DeviceItemViewModel target, bool refresh = false)
    {
        if (!refresh && LoadedFromUdid == target.Udid && Error is null)
            return;

        _loading?.Cancel();
        ResetVersions();
        var loading = new CancellationTokenSource();
        _loading = loading;
        var token = loading.Token;
        NeedsSignIn = false;
        _readingDevice = true;
        _historyUnavailable = false;
        _storefrontCheckFailed = false;
        _historyCount = null;
        OnPropertyChanged(nameof(LoadingText));
        IsLoading = true;
        Error = null;
        ClearForReload(LoadedFromUdid, target.Udid);
        LoadedFromUdid = null;
        try
        {
            var installed = await devices.GetUserAppsAsync(target.Udid, token);
            token.ThrowIfCancellationRequested();
            _readingDevice = false;
            OnPropertyChanged(nameof(LoadingText));
            var scan = await scanner.ScanWithStatusAsync(installed, cancellationToken: token, historyLoaded: count =>
                dispatcher.TryEnqueue(() =>
                {
                    if (!ReferenceEquals(_loading, loading) || token.IsCancellationRequested || !IsLoading) return;
                    _historyCount = count;
                    OnPropertyChanged(nameof(LoadingText));
                }));
            token.ThrowIfCancellationRequested();
            if (!ReferenceEquals(_loading, loading))
                return;

            _storefrontCheckFailed = scan.StorefrontCheckFailed;
            _historyUnavailable = scan.HistoryUnavailable;
            Footnote = StatusNote;
            var unavailable = scan.Apps.Where(app => app.IsUnavailableInRussia).ToList();
            var items = unavailable.Select(app =>
            {
                var installed = app.ToInstalledApp();
                var item = new AppItemViewModel(installed)
                {
                    Restore = app,
                    IsUnavailableInRussia = app.IsUnavailableInRussia,
                    TargetOsVersion = target.OsVersion,
                };
                item.RefreshLocalization();
                return item;
            }).ToList();
            SetItems(items, scan.Apps.Select(app => app.CatalogEntry).OfType<Perenos.Core.Catalog.RussianServiceApp>());
            OnPropertyChanged(nameof(SelectedText));
            LoadedFromUdid = target.Udid;
            _ = LoadIconsAsync(target.Udid, items, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception) when (token.IsCancellationRequested || !ReferenceEquals(_loading, loading))
        {
            // Some device backends report a disconnection after a canceled scan.
        }
        catch (IpatoolException ex) when (!token.IsCancellationRequested && ReferenceEquals(_loading, loading))
        {
            AppLog.Warn($"Could not load purchase history: {ex.Kind}");
            NeedsSignIn = ex.Kind is IpatoolErrorKind.NotSignedIn or IpatoolErrorKind.SessionExpired;
            Error = Loc.Get(ex.Kind switch
            {
                IpatoolErrorKind.Network => "Restore_Network",
                IpatoolErrorKind.KeychainAccess => "Restore_Keychain",
                _ => "Restore_HistoryFailed",
            });
        }
        catch (DeviceOperationException ex) when (!token.IsCancellationRequested && ReferenceEquals(_loading, loading))
        {
            AppLog.Warn($"Could not read apps for restoration: {ex.Kind} {ex.Message}");
            Error = ex.Kind switch
            {
                DeviceErrorKind.Disconnected or DeviceErrorKind.ServiceUnavailable => Loc.Get("Apps_Error_Disconnected"),
                DeviceErrorKind.Locked => Loc.Get("Device_Status_Unlock"),
                DeviceErrorKind.NotTrusted => Loc.Get("Device_Status_TapTrust"),
                _ => Loc.Format("Apps_Error_Generic", ex.Message),
            };
        }
        catch (Exception ex) when (!token.IsCancellationRequested && ReferenceEquals(_loading, loading))
        {
            AppLog.Warn("Could not prepare the restoration list.", ex);
            Error = Loc.Get(ex is HttpRequestException or OperationCanceledException ? "Restore_Network" : "Restore_HistoryFailed");
        }
        finally
        {
            if (!token.IsCancellationRequested && ReferenceEquals(_loading, loading))
                IsLoading = false;
        }
    }

    public void Reset()
    {
        _loading?.Cancel();
        ResetVersions();
        _storefrontCheckFailed = false;
        _historyUnavailable = false;
        LoadedFromUdid = null;
        NeedsSignIn = false;
        IsLoading = false;
        Error = null;
        Clear();
        ResetMarkedFilter();
        Filter = RestoreFilter.All;
        SearchText = "";
    }

    internal void ResetVersions()
    {
        _versions?.Cancel();
        _recentVersions = null;
    }

    /// <summary>Read the latest builds first and resume an interrupted picker on the same row.</summary>
    [RelayCommand]
    private async Task LoadVersionsAsync(AppItemViewModel item)
    {
        if (item.IsLoadingVersions || !item.CanChooseVersion)
            return;
        var versions = new CancellationTokenSource();
        _versions = versions;
        var token = versions.Token;
        // Each metadata lookup is a separate Apple request. Keep just the last row in memory.
        var previous = _recentVersions;
        if (previous?.Item != item || item.HasVersionMessage
            || Stopwatch.GetElapsedTime(previous.LoadedAt) >= TimeSpan.FromMinutes(5))
        {
            _recentVersions = previous = null;
            item.Versions.Clear();
        }
        item.VersionMessage = null;
        item.VersionProgress = Loc.Get("Restore_VersionsLoading");
        item.IsLoadingVersions = true;
        void OnItemChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AppItemViewModel.IsVersionsOpen) && !item.IsVersionsOpen)
                versions.Cancel();
        }
        item.PropertyChanged += OnItemChanged;
        try
        {
            var appId = item.App.AppStoreId!.Value;
            if (previous is null)
            {
                var ids = await scanner.GetVersionsAsync(appId, token);
                token.ThrowIfCancellationRequested();
                if (ids.Count == 0)
                {
                    item.VersionMessage = Loc.Get("Restore_VersionsEmpty");
                    return;
                }
                var newest = ids.Reverse().Distinct(StringComparer.Ordinal).Take(30).ToArray();
                _recentVersions = previous = new VersionList(item, newest, Stopwatch.GetTimestamp());
            }
            foreach (var id in previous.Ids.Skip(item.Versions.Count))
            {
                item.VersionProgress = Loc.Format("Restore_VersionDetails", item.Versions.Count + 1, previous.Ids.Length);
                AppVersionInfo info;
                try
                {
                    info = await scanner.GetVersionMetadataAsync(appId, id, token);
                }
                // A missing description affects one build. Session and connectivity
                // failures affect the entire request, so do not repeat them 30 times.
                catch (IpatoolException ex) when (!token.IsCancellationRequested
                    && ex.Kind is IpatoolErrorKind.AppNotFound or IpatoolErrorKind.TemporarilyUnavailable or IpatoolErrorKind.Unknown)
                {
                    info = new AppVersionInfo(id);
                }
                token.ThrowIfCancellationRequested();
                item.Versions.Add(info);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is IpatoolException or NotSupportedException or IOException or InvalidDataException or HttpRequestException or OperationCanceledException)
        {
            if (!token.IsCancellationRequested)
            {
                item.VersionMessage = Loc.Get(ex is IpatoolException { Kind: IpatoolErrorKind.NotSignedIn or IpatoolErrorKind.SessionExpired or IpatoolErrorKind.AccountMismatch }
                    ? "Restore_VersionsSignIn" : "Restore_VersionsFailed");
                AppLog.Warn($"Could not list versions for {item.App.PackageKey}: {ex.GetType().Name}");
            }
        }
        finally
        {
            item.PropertyChanged -= OnItemChanged;
            if (token.IsCancellationRequested)
                item.IsVersionsOpen = false;
            if (ReferenceEquals(_versions, versions))
                _versions = null;
            versions.Dispose();
            item.IsLoadingVersions = false;
        }
    }

    /// <summary>Stops a running version-list load so the row's version button unblocks at once.</summary>
    [RelayCommand]
    private void CancelVersions() => _versions?.Cancel();

    private async Task LoadIconsAsync(string udid, IReadOnlyList<AppItemViewModel> items, CancellationToken token)
    {
        // The catalog often knows only the App Store ID. SpringBoard needs the real bundle
        // identifier from the iPhone, and an empty key must never be shared between rows.
        var installed = items.Where(item => item.Restore?.Installed is not null && !string.IsNullOrWhiteSpace(item.App.BundleId))
            .ToLookup(item => item.App.BundleId, StringComparer.Ordinal);
        try
        {
            if (installed.Count > 0)
            {
                await devices.LoadIconsAsync(udid, installed.Select(group => group.Key).ToList(), (bundleId, png) =>
                {
                    if (token.IsCancellationRequested || !installed.Contains(bundleId))
                        return;
                    icons.Store(bundleId, png);
                    dispatcher.TryEnqueue(() =>
                    {
                        if (token.IsCancellationRequested)
                            return;
                        foreach (var item in installed[bundleId])
                            item.Icon = png;
                    });
                }, token);
            }
            foreach (var item in items)
            {
                if (token.IsCancellationRequested)
                    return;
                if (!item.HasIcon && !string.IsNullOrWhiteSpace(item.App.BundleId))
                    item.Icon = await icons.GetAsync(item.App.BundleId);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or DeviceOperationException)
        {
            AppLog.Debug($"Icon loading stopped: {ex.Message}");
        }
    }
}
