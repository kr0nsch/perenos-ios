using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Perenos.ViewModels;

namespace Perenos.Views;

public sealed partial class AppsStepView : UserControl
{
    public AppsStepView()
    {
        // InitializeComponent also binds the generated SearchBox field.
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(DoubleTappedEvent, OnDoubleTapped, RoutingStrategies.Bubble);
    }

    private void ClearQuery(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        vm.AppList.SearchText = "";
        FocusSearch();
    }

    /// <summary>Allow quick review only when no other items would be displaced.</summary>
    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not MainViewModel vm || e.Source is not Control control
            || control.DataContext is not AppItemViewModel item || !item.IsSelectable
            || control.FindAncestorOfType<Button>(includeSelf: true) is { } button && !button.Classes.Contains("app-row"))
            return;
        if (!vm.AppList.CanQuickOpen(item))
        {
            e.Handled = true;
            return;
        }
        item.IsSelected = true;
        if (vm.PrimaryCommand.CanExecute(null))
        {
            vm.PrimaryCommand.Execute(null);
            e.Handled = true;
        }
    }

    internal bool FocusSearch()
    {
        if (!SearchBox.IsEffectivelyVisible || !SearchBox.Focus()) return false;
        SearchBox.SelectAll();
        return true;
    }

    private bool FocusResult(int index)
    {
        if (index < 0 || index >= AppListBox.ItemCount) return false;
        AppListBox.ScrollIntoView(index);
        AppListBox.UpdateLayout();
        var container = AppListBox.ContainerFromIndex(index);
        var row = container?.GetVisualDescendants().OfType<ToggleButton>()
            .FirstOrDefault(button => button.Classes.Contains("app-row"));
        return row?.Focus(NavigationMethod.Directional) == true;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel { IsAppsStep: true, ShowRestoreSignIn: false } vm ||
            !vm.AppList.ShowList || e.KeyModifiers != KeyModifiers.None)
            return;

        if (e.Source is Button current && current.Classes.Contains("scope") &&
            e.Key is Key.Left or Key.Right or Key.Home or Key.End)
        {
            var count = Scopes.Children.Count;
            var index = Scopes.Children.IndexOf(current);
            if (index < 0) return;
            var next = e.Key switch
            {
                Key.Left => (index + count - 1) % count,
                Key.Right => (index + 1) % count,
                Key.Home => 0,
                _ => count - 1,
            };
            if (Scopes.Children[next] is Button { CommandParameter: RestoreFilter value } tab)
            {
                e.Handled = true;
                vm.Restore.SetFilterCommand.Execute(value);
                tab.Focus(NavigationMethod.Directional);
            }
        }
        else if (e.Key == Key.Escape && (SearchBox.IsFocused || AppListBox.IsKeyboardFocusWithin) && vm.AppList.CanClearQuery)
        {
            vm.AppList.SearchText = "";
            e.Handled = FocusSearch();
        }
        else if (e.Key == Key.Down && SearchBox.IsFocused)
        {
            e.Handled = FocusResult(0);
        }
        else if (e.Key is Key.Up or Key.Down && e.Source is ToggleButton { DataContext: AppItemViewModel row })
        {
            var index = AppListBox.Items.IndexOf(row);
            if (index < 0) return;
            e.Handled = e.Key == Key.Up && index == 0 ? FocusSearch()
                : FocusResult(index + (e.Key == Key.Down ? 1 : -1));
        }
        else if (e.Key == Key.Enter && e.Source is ListBoxItem && vm.PrimaryCommand.CanExecute(null))
        {
            vm.PrimaryCommand.Execute(null);
            e.Handled = true;
        }
    }
}
