using System.ComponentModel;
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

    public string? LoadedFromUdid { get; private set; }

    public bool NeedsSignIn { get; private set; }

    private bool _storefrontCheckFailed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAll), nameof(ShowPurchases), nameof(ShowCatalog), nameof(ShowSelected))]
    public partial RestoreFilter Filter { get; set; }

    public bool ShowAll => Filter == RestoreFilter.All;
    public bool ShowPurchases => Filter == RestoreFilter.Purchases;
    public bool ShowCatalog => Filter == RestoreFilter.Catalog;
    public bool ShowSelected => Filter == RestoreFilter.Selected;

    public string AllText => Loc.Format("Restore_FilterAll", TotalCount);
    public string PurchasesText => Loc.Format("Restore_FilterPurchases", All.Count(a => a.Restore?.InPurchaseHistory == true));
    public string CatalogText => Loc.Format("Restore_FilterCatalog", All.Count(a => a.Restore?.InPurchaseHistory == false));
    public string SelectedText => Loc.Format("Restore_FilterSelected", SelectedCount);
    public int SelectedCatalogCount => All.Count(a => a.IsSelected && a.Restore?.InPurchaseHistory == false);

    [RelayCommand]
    private void SetFilter(RestoreFilter value)
    {
        if (value == RestoreFilter.Selected)
            SearchText = "";
        Filter = value;
    }

    partial void OnFilterChanged(RestoreFilter value) => ApplyFilter();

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

    public override void RefreshLocalization()
    {
        Footnote = _storefrontCheckFailed ? Loc.Get("Restore_PartialResults") : "";
        base.RefreshLocalization();
    }

    public override string LoadingText => Loc.Get("Restore_Loading");

    public override string EmptyText => Loc.Get("Restore_Empty");

    public IReadOnlyList<InstalledApp> SelectedApps => All.Where(app => app.IsSelected).Select(app => app.App).ToList();

    public async Task LoadAsync(DeviceItemViewModel target, bool refresh = false)
    {
        if (!refresh && LoadedFromUdid == target.Udid && Error is null)
            return;

        _loading?.Cancel();
        _versions?.Cancel();
        var loading = new CancellationTokenSource();
        _loading = loading;
        var token = loading.Token;
        NeedsSignIn = false;
        IsLoading = true;
        Error = null;
        ClearForReload(LoadedFromUdid, target.Udid);
        LoadedFromUdid = null;
        try
        {
            var installed = await devices.GetUserAppsAsync(target.Udid, token);
            var scan = await scanner.ScanWithStatusAsync(installed, cancellationToken: token);
            token.ThrowIfCancellationRequested();
            if (!ReferenceEquals(_loading, loading))
                return;

            _storefrontCheckFailed = scan.StorefrontCheckFailed;
            Footnote = _storefrontCheckFailed ? Loc.Get("Restore_PartialResults") : "";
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
            SetItems(items);
            OnPropertyChanged(nameof(AllText));
            OnPropertyChanged(nameof(PurchasesText));
            OnPropertyChanged(nameof(CatalogText));
            OnPropertyChanged(nameof(SelectedText));
            LoadedFromUdid = target.Udid;
            _ = LoadIconsAsync(target.Udid, unavailable.Where(app => app.Installed is not null).Select(app => app.Owned.BundleId).ToList(), token);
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
        _versions?.Cancel();
        _storefrontCheckFailed = false;
        LoadedFromUdid = null;
        NeedsSignIn = false;
        IsLoading = false;
        Error = null;
        Clear();
        Filter = RestoreFilter.All;
        SearchText = "";
    }

    /// <summary>Fills the version picker for one row: every build with its display version, date and minimum iOS.</summary>
    [RelayCommand]
    private async Task LoadVersionsAsync(AppItemViewModel item)
    {
        if (item.IsLoadingVersions || !item.CanChooseVersion)
            return;
        var versions = new CancellationTokenSource();
        _versions = versions;
        var token = versions.Token;
        item.VersionMessage = null;
        item.Versions.Clear();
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
            var ids = await scanner.GetVersionsAsync(appId, token);
            token.ThrowIfCancellationRequested();
            if (ids.Count == 0)
                item.VersionMessage = Loc.Get("Restore_VersionsEmpty");
            // Newest first in the picker; cap the list so the flyout stays usable.
            foreach (var id in ids.Reverse().Take(30))
            {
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
            if (ReferenceEquals(_versions, versions))
                _versions = null;
            versions.Dispose();
            item.IsLoadingVersions = false;
        }
    }

    /// <summary>Stops a running version-list load so the row's version button unblocks at once.</summary>
    [RelayCommand]
    private void CancelVersions() => _versions?.Cancel();

    private async Task LoadIconsAsync(string udid, IReadOnlyList<string> installedIds, CancellationToken token)
    {
        try
        {
            await devices.LoadIconsAsync(udid, installedIds, (bundleId, png) =>
            {
                if (token.IsCancellationRequested)
                    return;
                icons.Store(bundleId, png);
                dispatcher.TryEnqueue(async () =>
                {
                    if (token.IsCancellationRequested)
                        return;
                    var item = All.FirstOrDefault(app => app.App.BundleId == bundleId);
                    if (item is not null)
                        item.Icon = await icons.GetAsync(bundleId);
                });
            }, token);
            foreach (var item in All)
            {
                if (token.IsCancellationRequested)
                    return;
                if (!item.HasIcon)
                    item.Icon = await icons.GetAsync(item.App.BundleId);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or DeviceOperationException)
        {
            AppLog.Debug($"Icon loading stopped: {ex.Message}");
        }
    }
}
