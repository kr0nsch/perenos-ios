using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perenos.Services;

namespace Perenos.ViewModels;

public enum AppSortMode
{
    Automatic,
    Name,
    SizeDescending,
}

/// <summary>
/// A searchable, checkable list of apps. The apps step shows either the apps on the source
/// iPhone (<see cref="AppsViewModel"/>) or the apps saved on this PC (<see cref="SavedAppsViewModel"/>).
/// </summary>
public abstract partial class AppListViewModel : ObservableObject
{
    private List<AppItemViewModel> _all = [];
    private ServiceNameIndex? _serviceIndex;
    private string? _serviceFamily;
    private int _serviceCount;
    private (string Text, bool ServiceOnly)? _queryBeforeSelection;

    public bool HasService => _serviceFamily is not null;
    public string ServiceHint => HasService ? Loc.Format("Search_FamilyHint", _serviceFamily!) : "";

    [ObservableProperty]
    public partial bool CanNarrowService { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ServiceFilterText))]
    public partial bool OnlyService { get; private set; }

    public string ServiceFilterText => OnlyService ? Loc.Get("Search_Broaden") : Loc.Format("Search_Narrow", _serviceCount);

    [RelayCommand]
    private void ToggleService()
    {
        OnlyService = !OnlyService;
        ApplyFilter();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MarkedButtonText))]
    public partial bool MarkedOnly { get; private set; }

    public string MarkedButtonText => MarkedOnly ? Loc.Get("Search_BackToAll") : Loc.Format("Restore_FilterSelected", SelectedCount);

    [RelayCommand]
    private void ToggleMarked()
    {
        if (!MarkedOnly && !HasSelection) return;
        MarkedOnly = !MarkedOnly;
        ApplySelectionFilter(MarkedOnly);
    }

    // Show every marked app, then return to the original results unless the user
    // entered a new query while reviewing the selection.
    protected void ApplySelectionFilter(bool selected)
    {
        if (selected)
            _queryBeforeSelection = (SearchText, OnlyService);
        var previous = _queryBeforeSelection;
        var query = selected ? "" : HasQuery ? SearchText : previous?.Text ?? "";
        if (!selected)
            _queryBeforeSelection = null;
        var restoreService = !selected && !HasQuery && previous?.ServiceOnly == true;
        if (SearchText == query)
            ApplyFilter();
        else
            SearchText = query;
        if (restoreService && HasService && !OnlyService)
            ToggleService();
    }

    protected void ResetMarkedFilter()
    {
        _queryBeforeSelection = null;
        MarkedOnly = false;
    }

    private (string Udid, Dictionary<string, AppItemViewModel.Choice> Choices)? _pendingChoices;
    private bool _changingSelection;

    [ObservableProperty]
    public partial IReadOnlyList<AppItemViewModel> Visible { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortButtonText), nameof(IsAutomaticSort), nameof(IsNameSort), nameof(IsSizeSort))]
    public partial AppSortMode SortMode { get; set; }

    protected virtual bool PrioritizePurchases => false;

    public bool CanRank => HasService || PrioritizePurchases;

    public bool IsAutomaticSort => CanRank && SortMode == AppSortMode.Automatic;

    public string SortButtonText => IsAutomaticSort ? RankText : IsSizeSort ? SortBySizeText : SortByNameText;

    public string RankText => Loc.Get(HasService ? "Search_Rank" : "Search_PurchasesFirst");

    public string SortByNameText => Loc.Get("Apps_SortByName");

    public string SortBySizeText => Loc.Get("Apps_SortBySize");

    public bool IsNameSort => !IsAutomaticSort && !IsSizeSort;

    public bool IsSizeSort => SortMode == AppSortMode.SizeDescending;

    [RelayCommand]
    private void SetSortMode(string mode) => SortMode = Enum.Parse<AppSortMode>(mode);

    partial void OnSortModeChanged(AppSortMode value) => ApplyFilter();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowList), nameof(ShowEmpty), nameof(ShowNoMatches))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(ShowList), nameof(ShowEmpty), nameof(ShowNoMatches))]
    public partial string? Error { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQuery), nameof(CanClearQuery))]
    public partial string SearchText { get; set; } = "";

    public bool CanClearQuery => !string.IsNullOrEmpty(SearchText);
    public bool HasQuery => !string.IsNullOrWhiteSpace(SearchText);

    public virtual string EmptyHeading => Loc.Get(MarkedOnly && !HasQuery ? "Search_NoneMarked" : "Apps_NoMatches");
    public virtual string EmptyHint => Loc.Get(MarkedOnly && !HasQuery ? "Search_MarkHint" : "Search_TryAgain");
    public virtual string EmptyAction => Loc.Get(MarkedOnly && !HasQuery ? "Search_BackToAll" : "Search_Clear");

    [RelayCommand]
    protected virtual void RecoverSearch()
    {
        if (MarkedOnly && !HasQuery) ToggleMarked();
        else SearchText = "";
    }

    public int HiddenCount => SelectedCount - Visible.Count(item => item.IsSelected);

    // Keep multi-selection intact even when another match was filtered out.
    public bool CanQuickOpen(AppItemViewModel item) =>
        item.IsSelectable && Visible.Contains(item) && !SelectedItems.Any(other => !ReferenceEquals(other, item));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectionSummary), nameof(HasSelection), nameof(SelectAllText), nameof(MarkedButtonText), nameof(HiddenCount))]
    public partial int SelectedCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowList), nameof(ShowEmpty), nameof(ShowNoMatches))]
    public partial int TotalCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowNoMatches))]
    public partial int VisibleCount { get; set; }

    /// <summary>Small print under the list, such as apps that can't be shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFootnote))]
    public partial string Footnote { get; set; } = "";

    [ObservableProperty]
    public partial string? FootnoteDetail { get; set; }

    public bool HasFootnote => Footnote.Length > 0;

    public bool HasError => !string.IsNullOrEmpty(Error);

    public bool ShowList => !IsLoading && !HasError && TotalCount > 0;

    public bool ShowEmpty => !IsLoading && !HasError && TotalCount == 0;

    public bool ShowNoMatches => ShowList && VisibleCount == 0;

    public bool HasSelection => SelectedCount > 0;

    public abstract string LoadingText { get; }

    public abstract string EmptyText { get; }

    public string SelectAllText
    {
        get
        {
            var selectable = Visible.Count(a => a.IsSelectable);
            if (selectable == 0) return Loc.Get("Apps_SelectAll");
            var marked = Visible.Count(a => a.IsSelected && a.IsSelectable);
            return marked == selectable ? Loc.Format("Search_Unmark", marked)
                : Loc.Format(marked == 0 ? "Search_Mark" : "Search_More", selectable - marked);
        }
    }

    public bool CanSelectVisible => Visible.Any(a => a.IsSelectable);

    public string SelectAllHint => Loc.Get("Apps_SelectVisibleHint");

    public virtual string SelectionSummary
    {
        get
        {
            if (SelectedCount == 0)
                return Loc.Get("Apps_NoneSelected");
            var bytes = SelectedBytes;
            var count = Loc.Plural("Apps_SelectedCount", SelectedCount);
            var minimum = bytes > 0 && _all.Any(a => a.IsSelected && a.App.SizeBytes is null) ? "≥ " : "";
            var summary = bytes > 0 ? $"{count}  ·  {minimum}{Format.Bytes(bytes)}" : count;
            var hidden = HiddenCount;
            return hidden > 0 ? Loc.Format("Apps_HiddenSelection", summary, hidden) : summary;
        }
    }

    public virtual void RefreshLocalization()
    {
        OnPropertyChanged((string?)null);
        foreach (var item in _all)
            item.RefreshLocalization();
    }

    protected IReadOnlyList<AppItemViewModel> All => _all;

    internal IEnumerable<AppItemViewModel> SelectedItems => All.Where(item => item.IsSelected);

    // Keep only the choices until the next successful refresh. A temporary disconnect
    // must not lose them, but another iPhone or an account reset must start fresh.
    protected void ClearForReload(string? previousUdid, string nextUdid)
    {
        var choices = previousUdid == nextUdid
            ? _all.Where(item => item.IsSelected || item.HasPinned)
                .DistinctBy(item => item.App.PackageKey)
                .ToDictionary(item => item.App.PackageKey, item => item.SnapshotChoice())
            : _pendingChoices is { } pending && pending.Udid == nextUdid ? pending.Choices : null;
        Clear();
        if (choices is { Count: > 0 })
            _pendingChoices = (nextUdid, choices);
    }

    protected long SelectedBytes => _all.Where(a => a.IsSelected).Sum(a => a.App.SizeBytes ?? 0);

    public void ClearSelection() => SetSelection(_all, false);

    [RelayCommand]
    private void ToggleSelectAll()
    {
        var scope = Visible.Where(a => a.IsSelectable).ToList();
        SetSelection(scope, scope.Any(a => !a.IsSelected));
    }

    private void SetSelection(IEnumerable<AppItemViewModel> items, bool selected)
    {
        // A single selection notification avoids rescanning a large catalog once per row.
        _changingSelection = true;
        try
        {
            foreach (var item in items)
                item.IsSelected = selected;
        }
        finally
        {
            _changingSelection = false;
            UpdateSelection();
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        OnlyService = false;
        ApplyFilter();
    }

    protected virtual void UpdateSelection()
    {
        SelectedCount = _all.Count(a => a.IsSelected);
        if (MarkedOnly) ApplyFilter();
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_changingSelection && e.PropertyName == nameof(AppItemViewModel.IsSelected))
            UpdateSelection();
    }

    protected virtual bool InFilter(AppItemViewModel item) => !MarkedOnly || item.IsSelected;

    protected virtual void UpdateSearchCounts(IReadOnlyList<AppItemViewModel> matches) { }

    protected void SetItems(List<AppItemViewModel> items, IEnumerable<Perenos.Core.Catalog.RussianServiceApp>? catalog = null)
    {
        if (_pendingChoices is { } pending)
        {
            foreach (var item in items)
                if (pending.Choices.TryGetValue(item.App.PackageKey, out var choice))
                    item.RestoreChoice(choice);
            _pendingChoices = null;
        }
        foreach (var item in _all)
            item.PropertyChanged -= OnItemChanged;
        _all = items;
        _serviceIndex = catalog is null ? null : ServiceNameIndex.For(catalog);
        foreach (var item in items)
            item.PropertyChanged += OnItemChanged;
        TotalCount = items.Count;
        SelectedCount = items.Count(a => a.IsSelected);
        ApplyFilter();
    }

    protected void Clear()
    {
        _pendingChoices = null;
        SetItems([]);
        Footnote = "";
        FootnoteDetail = null;
    }

    protected void ApplyFilter()
    {
        var query = HasQuery ? AppItemViewModel.PrepareSearch(SearchText, AppItemViewModel.ParseAppStoreId(SearchText),
            _all, _serviceIndex ?? ServiceNameIndex.Default) : null;
        var results = query is null ? _all : _all.Where(query.Matches).ToList();
        _serviceFamily = query?.Family is not null && results.Any(query.InFamily) ? query.Family : null;
        if (!HasService) OnlyService = false;
        _serviceCount = HasService ? results.Count(item => InFilter(item) && query!.InFamily(item)) : 0;
        CanNarrowService = OnlyService || _serviceCount > 0 && _serviceCount < results.Count(InFilter);
        if (OnlyService)
            results = results.Where(query!.InFamily).ToList();
        OnPropertyChanged(nameof(HasService));
        OnPropertyChanged(nameof(ServiceHint));
        OnPropertyChanged(nameof(ServiceFilterText));
        OnPropertyChanged(nameof(SortButtonText));
        OnPropertyChanged(nameof(RankText));
        OnPropertyChanged(nameof(CanRank));
        OnPropertyChanged(nameof(IsNameSort));
        OnPropertyChanged(nameof(IsAutomaticSort));
        UpdateSearchCounts(results);
        var matches = results.Where(InFilter);
        // Keep incompatible saved apps in their own group at the bottom, whatever the sort mode.
        var ordered = matches.OrderByDescending(a => a.IsSelectable);
        var ranked = SortMode switch
        {
            AppSortMode.SizeDescending => ordered.ThenByDescending(a => a.App.SizeBytes ?? -1),
            AppSortMode.Automatic when CanRank => ordered.ThenBy(a => query?.Priority(a) ?? 0)
                .ThenByDescending(a => a.Restore?.InPurchaseHistory == true),
            _ => ordered,
        };
        var sorted = ranked.ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase);
        var visible = sorted.ThenBy(a => a.App.BundleId, StringComparer.OrdinalIgnoreCase).ToList();
        var headerShown = false;
        for (var i = 0; i < visible.Count; i++)
        {
            visible[i].ShowSeparator = i > 0;
            visible[i].ShowSectionHeader = !visible[i].IsSelectable && !headerShown && visible[i].SectionHeader.Length > 0;
            headerShown |= visible[i].ShowSectionHeader;
        }

        Visible = visible;
        VisibleCount = visible.Count;
        OnPropertyChanged(nameof(HiddenCount));
        OnPropertyChanged(nameof(EmptyHeading));
        OnPropertyChanged(nameof(EmptyHint));
        OnPropertyChanged(nameof(EmptyAction));
        OnPropertyChanged(nameof(CanSelectVisible));
        OnPropertyChanged(nameof(SelectAllText));
        OnPropertyChanged(nameof(SelectionSummary));
    }
}
