using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Perenos.Views;

namespace Perenos.Ui.Tests;

public sealed partial class AppBuilderTests
{
    // Assert the painted template parts as well as the public properties. Fluent's
    // popup borders, selection surfaces and focus adorners can override the host.
    private static IEnumerable<T> Rendered<T>(Visual root) where T : Control =>
        root.GetVisualDescendants().OfType<T>().Where(c => c.IsEffectivelyVisible && c.Bounds is { Width: > 0, Height: > 0 });

    private static ContentPresenter Surface(TemplatedControl control) =>
        Assert.Single(Rendered<ContentPresenter>(control), part =>
            ReferenceEquals(part.TemplatedParent, control) && part.Name == "PART_ContentPresenter");

    private static void AssertRounded(TemplatedControl control, double radius)
    {
        Assert.Equal(new CornerRadius(radius), control.CornerRadius);
        Assert.Equal(control.CornerRadius, Surface(control).CornerRadius);
    }

    private static void AssertInset(Border frame, Visual first, double innerRadius)
    {
        double inset = frame.CornerRadius.TopLeft - innerRadius;
        var bounds = BoundsIn(first, frame);
        Assert.True(inset > 0);
        Assert.InRange(bounds.Left, inset - 0.6, inset + 0.6);
        Assert.InRange(bounds.Top, inset - 0.6, inset + 0.6);
    }

    private static Border FocusRing(Window window, Control target, double radius)
    {
        Assert.True(target.Focus(NavigationMethod.Tab));
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var ring = Assert.Single(Rendered<Border>(window), b => b.Classes.Contains("focus-ring"));
        // A second Fluent focus adorner can cover an otherwise round template.
        Assert.DoesNotContain(Rendered<Border>(window), part =>
            part.TemplatedParent is null && part.CornerRadius == default && part.BorderThickness == new Thickness(2)
            && BoundsIn(part, window) == BoundsIn(ring, window));
        Assert.False(ring.IsHitTestVisible);
        Assert.NotNull(ring.BorderBrush);
        Assert.Equal(new Thickness(2), ring.BorderThickness);
        Assert.Equal(new CornerRadius(radius), ring.CornerRadius);
        return ring;
    }

    [AvaloniaTheory]
    [InlineData(false, "ru-RU")]
    [InlineData(true, "en-US")]
    public async Task RoundedCommandsKeepTheirContourOnHoverPressAndKeyboardFocus(bool dark, string language)
    {
        var window = Track(CreateWindow(language, 680));
        window.Height = 600;
        var previousTheme = Application.Current!.RequestedThemeVariant;
        try
        {
            Application.Current.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            await window.ViewModel.Account.RefreshAsync();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var card = Assert.Single(Rendered<Border>(window), b => b.Classes.Contains("inset"));
            var choices = Rendered<Button>(card).Where(b => b.Classes.Contains("choice")).ToArray();
            Assert.Equal(3, choices.Length);
            Assert.Equal(new CornerRadius(16), card.CornerRadius);
            Assert.All(choices, b => AssertRounded(b, 10));
            AssertInset(card, choices[0], 10);
            Assert.All(Rendered<Button>(window).Where(b => b.Classes.Contains("caption")), b => AssertRounded(b, 10));
            var enter = Assert.Single(Rendered<Button>(window), b => b.Classes.Contains("secondary"));
            Assert.Equal(44, enter.Bounds.Height);
            AssertRounded(enter, 22);
            var ring = FocusRing(window, enter, 22);
            var position = BoundsIn(enter, window);
            Assert.Equal(position, BoundsIn(ring, window));
            window.MouseMove(position.Center);
            Assert.True(enter.IsPointerOver);
            AssertRounded(enter, 22);
            window.MouseDown(position.Center, MouseButton.Left);
            Assert.True(enter.IsPressed);
            AssertRounded(enter, 22);
            var away = new Point(5, 65);
            window.MouseMove(away);
            window.MouseUp(away, MouseButton.Left);
            Assert.False(enter.IsPressed);
            // Fluent animates a short scale transform while the pointer is down.
            await Until(() => BoundsIn(enter, window) == position);
            Assert.Empty(window.OwnedWindows);

            var confirmation = MessageWindow.ConfirmAsync(window, false);
            var dialog = Assert.Single(window.OwnedWindows.OfType<MessageWindow>());
            try
            {
                var confirm = dialog.FindControl<Button>("ConfirmButton")!;
                await Until(() => dialog.FindControl<Button>("ContinueButton")!.IsFocused);
                AssertRounded(dialog.FindControl<Button>("ContinueButton")!, 22);
                AssertRounded(confirm, 22);
                Assert.Equal(BoundsIn(confirm, dialog), BoundsIn(FocusRing(dialog, confirm, 22), dialog));
                SendShortcut(dialog, PhysicalKey.Escape);
                await Until(() => confirmation.IsCompleted);
                Assert.False(await confirmation);
            }
            finally
            {
                if (dialog.IsVisible) dialog.Close();
            }
        }
        finally
        {
            Application.Current.RequestedThemeVariant = previousTheme;
            window.Close();
        }
    }

    [AvaloniaFact]
    public void RoundedSettingsUseConcentricTabsSwitchAndPopupRows()
    {
        var window = Track(CreateWindow("ru-RU"));
        var dialog = new SettingsWindow(window.ViewModel) { Width = 480, Height = 470 };
        dialog.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            dialog.UpdateLayout();
            var tabs = Assert.Single(Rendered<Border>(dialog), b => b.Classes.Contains("segments"));
            var sections = Rendered<TabItem>(tabs).ToList();
            Assert.Equal(3, sections.Count);
            Assert.Equal(new CornerRadius(14), tabs.CornerRadius);
            Assert.All(sections, section => AssertRounded(section, 10));
            AssertInset(tabs, sections[0], 10);
            var activeTab = sections[0];
            var tabRing = FocusRing(dialog, activeTab, 10);
            Assert.Equal(BoundsIn(activeTab, dialog), BoundsIn(tabRing, dialog));
            Assert.Equal(sections[0].Bounds.Height + 8, tabs.Bounds.Height);
            AssertRounded(Assert.Single(Rendered<Button>(dialog), b => b.Classes.Contains("primary")), 22);

            var toggle = Rendered<ToggleSwitch>(dialog).First();
            var track = Assert.Single(Rendered<Border>(toggle), b => b.Name == "OuterBorder");
            var ring = FocusRing(dialog, toggle, 16);
            Assert.Equal(BoundsIn(track, dialog).Center, BoundsIn(ring, dialog).Center);
            Assert.Equal(BoundsIn(toggle, dialog), BoundsIn(ring, dialog));
            Assert.Equal(track.Bounds.Height / 2, track.CornerRadius.TopLeft);
            var original = toggle.IsChecked;
            var center = BoundsIn(track, dialog).Center;
            dialog.MouseMove(center);
            dialog.MouseDown(center, MouseButton.Left);
            dialog.MouseUp(center, MouseButton.Left);
            Assert.NotEqual(original, toggle.IsChecked);
            SendShortcut(dialog, PhysicalKey.Space);
            Assert.Equal(original, toggle.IsChecked);

            var box = dialog.FindControl<ComboBox>("ThemeBox")!;
            FocusRing(dialog, box, 10);
            box.IsDropDownOpen = true;
            Dispatcher.UIThread.RunJobs();
            dialog.UpdateLayout();
            var popup = Assert.Single(Rendered<Border>(dialog), b => b.Name == "PopupBorder");
            var items = Rendered<ComboBoxItem>(popup).ToList();
            Assert.Equal(new CornerRadius(16), popup.CornerRadius);
            Assert.NotEmpty(items);
            Assert.All(items, item => AssertRounded(item, 10));
            AssertInset(popup, items[0], 10);
            box.IsDropDownOpen = false;
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task RoundedSearchFilterAndSelectionUseThePaintedRowShape()
    {
        var window = Track(CreateWindow("ru-RU", 680));
        window.Height = 600;
        var vm = window.ViewModel;
        await vm.Account.RefreshAsync();
        await SignInToDemoAsync(vm.Account);
        vm.RestoreAppsCommand.Execute(null);
        await Until(() => vm.Source?.IsReady == true);
        window.UpdateLayout();
        var phone = Rendered<Button>(window).First(b => b.Classes.Contains("device"));
        var devices = phone.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("inset"));
        AssertInset(devices, phone, 10);
        AssertRounded(phone, 10);
        await vm.PrimaryCommand.ExecuteAsync(null);
        await Until(() => vm.Restore.ShowList && Rendered<ToggleButton>(window).Any(b => b.Classes.Contains("app-row")));
        window.UpdateLayout();

        var search = Assert.Single(Rendered<TextBox>(window), t => t.Name == "SearchBox");
        Assert.True(search.Focus(NavigationMethod.Tab));
        window.UpdateLayout();
        var field = Assert.Single(Rendered<Border>(search), b => b.Name == "PART_BorderElement");
        Assert.Equal(new CornerRadius(10), field.CornerRadius);
        var filters = Assert.Single(Rendered<Border>(window), b => b.Classes.Contains("segments"));
        var scopes = Rendered<Button>(filters).ToList();
        Assert.Equal(4, scopes.Count);
        Assert.All(scopes, b => AssertRounded(b, 10));
        AssertInset(filters, scopes[0], 10);

        var advance = window.FindControl<Button>("AdvanceButton")!;
        Assert.False(advance.IsEffectivelyEnabled);
        AssertRounded(advance, 22);
        var row = Rendered<ToggleButton>(window).First(b => b.Classes.Contains("app-row"));
        var frame = row.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("inset"));
        AssertInset(frame, row, 10);
        AssertRounded(row, 10);
        var halo = FocusRing(window, row, 10);
        Assert.Equal(BoundsIn(row, window), BoundsIn(halo, window));
        SendShortcut(window, PhysicalKey.Space);
        Assert.True(row.IsChecked);
        AssertRounded(row, 10);
        Assert.True(advance.IsEffectivelyEnabled);
        AssertRounded(advance, 22);

        var sort = Assert.Single(Rendered<Button>(window), b => b.Flyout is MenuFlyout);
        var flyout = Assert.IsType<MenuFlyout>(sort.Flyout);
        flyout.ShowAt(sort);
        try
        {
            await Until(() => Rendered<MenuItem>(window).Any());
            var menu = Assert.Single(Rendered<MenuFlyoutPresenter>(window));
            var outer = Assert.Single(Rendered<Border>(menu), b => b.Name == "LayoutRoot");
            Assert.Equal(new CornerRadius(16), outer.CornerRadius);
            var parts = Rendered<Border>(menu).Where(b => b.Name == "PART_LayoutRoot" && b.TemplatedParent is MenuItem).ToList();
            Assert.NotEmpty(parts);
            Assert.All(parts, part => Assert.Equal(new CornerRadius(10), part.CornerRadius));
            AssertInset(outer, parts[0], 10);
        }
        finally
        {
            flyout.Hide();
            window.Close();
        }
    }
}
