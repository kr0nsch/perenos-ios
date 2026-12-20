using Avalonia.Controls;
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

    /// <summary>Double-click a row to install just that app, without ticking checkboxes.</summary>
    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not MainViewModel vm || e.Source is not Control control
            || control.DataContext is not AppItemViewModel item || !item.IsSelectable
            || control.FindAncestorOfType<Button>(includeSelf: true) is { } button && !button.Classes.Contains("app-row"))
            return;
        vm.AppList.ClearSelection();
        item.IsSelected = true;
        if (vm.PrimaryCommand.CanExecute(null))
        {
            vm.PrimaryCommand.Execute(null);
            e.Handled = true;
        }
    }

    internal bool FocusSearch() => SearchBox.IsEffectivelyVisible && SearchBox.Focus();

    /// <summary>Escape clears the active search. Enter keeps the focused control's native behavior.</summary>
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
            return;

        if (e.Key == Key.Escape && SearchBox.IsFocused && vm.AppList.SearchText.Length > 0)
        {
            vm.AppList.SearchText = "";
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && e.Source is not (TextBox or Button) && vm.PrimaryCommand.CanExecute(null))
        {
            vm.PrimaryCommand.Execute(null);
            e.Handled = true;
        }
    }

}
