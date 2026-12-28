using Perenos.Core.Devices;
using Perenos.ViewModels;

namespace Perenos.ViewModel.Tests;

public sealed class AppListViewModelTests
{
    [Fact]
    public void SortsByNameAndThenBySize()
    {
        var vm = new TestAppList();
        vm.Replace(Item("small", "Alpha", 100), Item("large", "Zulu", 5000), Item("medium", "Beta", 500));

        Assert.Equal(["Alpha", "Beta", "Zulu"], vm.Visible.Select(a => a.Name));

        vm.SetSortModeCommand.Execute("SizeDescending");

        Assert.Equal(AppSortMode.SizeDescending, vm.SortMode);
        Assert.True(vm.IsSizeSort);
        Assert.False(vm.IsNameSort);
        Assert.Equal(["Zulu", "Beta", "Alpha"], vm.Visible.Select(a => a.Name));
        Assert.Equal([5000L, 500L, 100L], vm.Visible.Select(a => a.App.SizeBytes ?? -1));
    }

    [Fact]
    public void SortingKeepsIncompatibleAppsAtTheBottom()
    {
        var vm = new TestAppList();
        vm.Replace(
            Item("small", "Compatible", 100),
            Item("blocked", "Unavailable", 9000, selectable: false));

        vm.SortMode = AppSortMode.SizeDescending;

        Assert.Equal(["Compatible", "Unavailable"], vm.Visible.Select(a => a.Name));
        Assert.True(vm.Visible[1].ShowSectionHeader);
    }

    [Fact]
    public void BulkSelectionReportsOneTotalEvenWithALargeCatalog()
    {
        var vm = new TestAppList();
        vm.Replace(Enumerable.Range(1, 2000).Select(n => Item(n.ToString(), $"Demo {n}", n)).ToArray());
        var changes = 0;
        vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(vm.SelectedCount)) changes++; };
        vm.ToggleSelectAllCommand.Execute(null);
        Assert.Equal(2000, vm.SelectedCount);
        Assert.Equal(1, changes);
        vm.ClearSelection();
        Assert.Equal(0, vm.SelectedCount);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void SearchMatchesSavedAppsAppleAccount()
    {
        var vm = new TestAppList();
        vm.Replace(
            Item("one", "Weather", 100, account: "owner@example.com"),
            Item("two", "Maps", 100, account: "other@example.com"));

        vm.SearchText = "OWNER@example";

        Assert.Equal("Weather", Assert.Single(vm.Visible).Name);
    }

    [Fact]
    public void SortingDoesNotChangeFilteredSelectAllScope()
    {
        var vm = new TestAppList();
        vm.Replace(Item("a", "Alpha", 100), Item("b", "Beta", 500), Item("c", "Alphabet", 900));
        vm.SearchText = "Alpha";
        vm.SortMode = AppSortMode.SizeDescending;

        vm.ToggleSelectAllCommand.Execute(null);

        Assert.True(vm.Visible.All(a => a.IsSelected));
        Assert.Equal(2, vm.SelectedCount);
        Assert.False(vm.AllItems.Single(a => a.App.BundleId == "b").IsSelected);
    }

    [Fact]
    public void SearchMatchesPastedAppStoreLinkAndNumericId()
    {
        var item = new AppItemViewModel(new InstalledApp("com.example.x", "X", "1.0", null, 123456, null, null, null, 1));

        Assert.True(item.Matches("https://apps.apple.com/ru/app/x/id123456"));
        Assert.True(item.Matches("123456"));
        Assert.True(item.Matches("com.example.x"));
        Assert.False(item.Matches("999999"));
        Assert.False(item.Matches("https://apps.apple.com/ru/app/x/id999999"));
    }

    [Theory]
    [InlineData("123456", 123456L)]
    [InlineData("https://apps.apple.com/ru/app/x/id123456", 123456L)]
    [InlineData("apps.apple.com/app/id42", 42L)]
    [InlineData("weather", null)]
    [InlineData("", null)]
    public void ParsesAppStoreIdFromQuery(string query, long? expected) =>
        Assert.Equal(expected, AppItemViewModel.ParseAppStoreId(query));

    [Fact]
    public void ShowSelectedIncludesHiddenAppsAndRestoresSearchEvenAfterClearingSelection()
    {
        var vm = new TestAppList();
        vm.Replace(Item("a", "Alpha", 2), Item("b", "Beta", 3), Item("c", "Gamma", 4));
        vm.AllItems[0].IsSelected = true;
        vm.AllItems[2].IsSelected = true;
        vm.SearchText = "Beta";
        Assert.Equal(2, vm.HiddenCount);

        vm.ToggleMarkedCommand.Execute(null);
        Assert.True(vm.MarkedOnly);
        Assert.Empty(vm.SearchText);
        Assert.Equal(["Alpha", "Gamma"], vm.Visible.Select(item => item.Name));
        vm.ToggleSelectAllCommand.Execute(null);
        Assert.Empty(vm.Visible);
        Assert.True(vm.ShowNoMatches);
        vm.RecoverSearchCommand.Execute(null);
        Assert.False(vm.MarkedOnly);
        Assert.Equal("Beta", vm.SearchText);
        Assert.Equal("Beta", Assert.Single(vm.Visible).Name);
        Assert.False(vm.HasSelection);
    }

    private static AppItemViewModel Item(string id, string name, long size, string? account = null, bool selectable = true) =>
        new(new InstalledApp(id, name, "1.0", "Developer", 42, null, account, null, size))
        {
            Account = account,
            IsSelectable = selectable,
            SectionHeader = selectable ? "" : "Unavailable",
        };

    private sealed class TestAppList : AppListViewModel
    {
        public override string LoadingText => "Loading";

        public override string EmptyText => "Empty";

        public IReadOnlyList<AppItemViewModel> AllItems => All;

        public void Replace(params AppItemViewModel[] items) => SetItems(items.ToList());
    }
}
