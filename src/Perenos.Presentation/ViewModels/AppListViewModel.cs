using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perenos.Services;

namespace Perenos.ViewModels;

public enum AppSortMode
{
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
    private (string Udid, Dictionary<string, AppItemViewModel.Choice> Choices)? _pendingChoices;
    private bool _changingSelection;

    [ObservableProperty]
    public partial IReadOnlyList<AppItemViewModel> Visible { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortButtonText), nameof(IsNameSort), nameof(IsSizeSort))]
    public partial AppSortMode SortMode { get; set; }

    public string SortButtonText => Loc.Get(SortMode == AppSortMode.Name ? "Apps_SortByName" : "Apps_SortBySize");

    public string SortByNameText => Loc.Get("Apps_SortByName");

    public string SortBySizeText => Loc.Get("Apps_SortBySize");

    public bool IsNameSort => SortMode == AppSortMode.Name;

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
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectionSummary), nameof(HasSelection), nameof(SelectAllText))]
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

    public string SelectAllText => CanSelectVisible && Visible.All(a => !a.IsSelectable || a.IsSelected)
        ? Loc.Get("Apps_DeselectAll") : Loc.Get("Apps_SelectAll");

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
            var hidden = SelectedCount - Visible.Count(item => item.IsSelected);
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

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    protected virtual void UpdateSelection() => SelectedCount = _all.Count(a => a.IsSelected);

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_changingSelection && e.PropertyName == nameof(AppItemViewModel.IsSelected))
            UpdateSelection();
    }

    protected virtual bool InFilter(AppItemViewModel item) => true;

    protected void SetItems(List<AppItemViewModel> items)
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
        var search = SearchText.Trim();
        var storeId = AppItemViewModel.ParseAppStoreId(search);
        var matches = _all.Where(a => InFilter(a) && a.Matches(search, storeId));
        // Keep incompatible saved apps in their own group at the bottom, whatever the sort mode.
        var ordered = matches.OrderByDescending(a => a.IsSelectable);
        var sorted = SortMode == AppSortMode.SizeDescending
            ? ordered.ThenByDescending(a => a.App.SizeBytes ?? -1).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            : ordered.ThenByDescending(a => a.Restore?.InPurchaseHistory == true)
                .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase);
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
        OnPropertyChanged(nameof(CanSelectVisible));
        OnPropertyChanged(nameof(SelectAllText));
        OnPropertyChanged(nameof(SelectionSummary));
    }
}
