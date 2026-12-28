using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Perenos.Core.Devices;
using Perenos.Core.Transfer;
using Perenos.ViewModels;
using Perenos.Services;
using Perenos.Views;

namespace Perenos.Ui.Tests;

public sealed partial class AppBuilderTests
{
    [AvaloniaTheory]
    [InlineData("ru-RU")]
    [InlineData("en-US")]
    public async Task SignInGivesFocusToTheCurrentFieldAndEscapeClearsSecrets(string language)
    {
        var window = Track(CreateWindow(language));
        var account = window.ViewModel.Account;
        await account.RefreshAsync();
        var dialog = new SignInWindow(account) { Width = 440, Height = 452 };
        var dismissed = dialog.ShowDialog(window);
        var fields = dialog.GetVisualDescendants().OfType<TextBox>().ToList();
        var email = fields.Single(f => f.Name == "EmailField");
        var password = fields.Single(f => f.Name == "PasswordField");
        var code = fields.Single(f => f.Name == "CodeField");
        try
        {
            await Until(() => email.IsFocused);
            var placeholder = email.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "PART_Placeholder");
            Assert.Equal(1, placeholder.Opacity);
            email.Text = "demo@example.com";
            SendShortcut(dialog, PhysicalKey.Enter);
            Assert.True(password.IsFocused);
            Assert.False(password.IsUndoEnabled);
            Assert.False(code.IsUndoEnabled);
            password.Text = "test";
            SendShortcut(dialog, PhysicalKey.Enter);
            await Until(() => account.IsCodeRequired && code.IsFocused);
            code.Text = "45xx";
            Assert.True(account.HasCodeFormatError);
            Assert.False(account.SignInCommand.CanExecute(null));
            code.Text = "012-345";
            Assert.True(account.SignInCommand.CanExecute(null));
            SendShortcut(dialog, PhysicalKey.Escape);
            await Until(() => dismissed.IsCompleted);
            Assert.False(account.IsCodeRequired);
            Assert.Empty(account.InputCode);
            Assert.Empty(account.InputPassword);
        }
        finally
        {
            if (dialog.IsVisible) dialog.Close();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task CancelingOrFailingToPickAFolderDoesNotLoseTheUsersLibrary()
    {
        var window = Track(CreateWindow("ru-RU", 680));
        window.Height = 600;
        var vm = window.ViewModel;
        await vm.TransferLaterCommand.ExecuteAsync(null);
        var original = vm.Library.Folder;
        vm.FolderPicker = () => throw new UnauthorizedAccessException("private-path");
        await vm.ChangeFolderCommand.ExecuteAsync(null);
        window.UpdateLayout();
        Assert.True(vm.Library.HasFolderError);
        Assert.Equal(Loc.Get("Folder_PickerFailed"), vm.Library.FolderError);
        Assert.DoesNotContain("private-path", vm.Library.FolderError);
        Assert.Equal(original, vm.Library.Folder);
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
            t => t.IsEffectivelyVisible && t.Text == vm.Library.FolderError);
        vm.FolderPicker = () => Task.FromResult<string?>(null);
        await vm.ChangeFolderCommand.ExecuteAsync(null);
        Assert.False(vm.Library.HasFolderError);
        Assert.Equal(original, vm.Library.Folder);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData("ru-RU")]
    [InlineData("en-US")]
    public async Task LongDeviceNamesKeepTheLicenseExplanationAndAccessibleName(string language)
    {
        var window = await OpenCompactRestoreAsync(language);
        var phone = Assert.IsType<DeviceItemViewModel>(window.ViewModel.Source);
        phone.Name = new string('Я', 17) + "👨‍👩‍👧‍👦" + new string('Я', 70) + " Pro 25";
        window.ViewModel.RefreshLocalization();
        window.UpdateLayout();
        var subtitle = window.GetVisualDescendants().OfType<TextBlock>()
            .Single(t => t.IsEffectivelyVisible && t.Text == window.ViewModel.AppsSubtitleDisplay);
        Assert.Contains("👨‍👩‍👧‍👦… Pro 25", subtitle.Text);
        Assert.Contains("Apple", subtitle.Text);
        Assert.Contains(phone.Name, AutomationProperties.GetName(subtitle));
        foreach (var scale in new[] { 1, 1.25, 1.5, 2 })
        {
            window.SetRenderScaling(scale);
            window.UpdateLayout();
            Assert.Equal(scale, window.RenderScaling);
            Assert.DoesNotContain(subtitle.TextLayout.TextLines, line => line.HasCollapsed || line.HasOverflowed);
            AssertVisibleTextWithinWindow(window);
        }
        window.Close();
    }

    [AvaloniaFact]
    public async Task ReviewingTheSelectionRestoresTheServiceFilterUnlessANewQueryWasEntered()
    {
        var window = await OpenCompactRestoreAsync();
        var list = window.ViewModel.Restore;
        var hidden = list.Visible.Single(item => item.App.AppStoreId == 353127685);
        hidden.IsSelected = true;
        list.SearchText = "вк";
        list.ToggleServiceCommand.Execute(null);
        Assert.True(list.OnlyService);
        var filters = window.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("scope")).ToList();
        Assert.True(filters[0].Focus());
        SendShortcut(window, PhysicalKey.ArrowRight);
        Assert.True(list.ShowPurchases);
        Assert.True(filters[1].IsFocused);
        SendShortcut(window, PhysicalKey.ArrowRight);
        Assert.True(list.ShowCatalog);
        Assert.True(filters[2].IsFocused);
        Assert.Equal(Loc.Get("Search_ActiveFilter"), AutomationProperties.GetHelpText(filters[2]));
        Assert.Contains(list.Visible, row => row.App.AppStoreId == 6812868768);
        Assert.All(list.Visible, row => Assert.Equal("ВКонтакте", row.Restore?.ServiceFamily));
        SendShortcut(window, PhysicalKey.End);
        Assert.True(list.ShowSelected);
        Assert.Same(hidden, Assert.Single(list.Visible));
        Assert.False(list.OnlyService);
        SendShortcut(window, PhysicalKey.Home);
        Assert.True(list.ShowAll);
        Assert.Equal("вк", list.SearchText);
        Assert.True(list.OnlyService);
        Assert.Equal(1, list.HiddenCount);
        list.SetFilterCommand.Execute(RestoreFilter.Selected);
        list.SearchText = "СБОЛ";
        list.SetFilterCommand.Execute(RestoreFilter.All);
        Assert.Equal("СБОЛ", list.SearchText);
        Assert.False(list.OnlyService);
        Assert.True(hidden.IsSelected);
        window.Close();
    }

    [AvaloniaFact]
    public void TextAndControlColorsStayLegibleOnTheirActualSurfaces()
    {
        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            Color Brush(string name)
            {
                Assert.True(Application.Current!.TryGetResource(name, theme, out var value), name);
                return Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
            }

            void Check(string ink, string surface, string? layer = null, double minimum = 4.5)
            {
                var background = Brush(surface);
                if (layer is not null)
                {
                    var tint = Brush(layer);
                    background = Blend(tint, background, tint.A / 255d);
                }

                var score = Contrast(Brush(ink), background);
                Assert.True(score >= minimum, $"{theme} {ink} on {surface} {layer}: {score:F2}:1");
            }

            foreach (var button in new[] { "AccentButtonBrush", "AccentButtonPressedBrush", "AccentButtonHoverBrush",
                "DangerButtonBrush", "DangerButtonHoverBrush" })
                Check("OnAccentBrush", button);
            foreach (var state in new[] { "ToggleSwitchFillOn", "ToggleSwitchFillOnPressed", "ToggleSwitchFillOnPointerOver" })
                Check("ToggleSwitchKnobFillOn", state, minimum: 3);
            Check("AccentTextBrush", "SegmentBrush");
            Check("SegmentOutlineBrush", "SegmentBrush", minimum: 3);
            Check("SegmentOutlineBrush", "BackgroundBrush", "SubtleBrush", minimum: 3);
            foreach (var background in new[] { "CardBrush", "BackgroundBrush" })
            {
                Check("TextBrush", background);
                Check("SecondaryTextBrush", background);
                Check("SecondaryTextBrush", background, "SubtleBrush");
                Check("AccentTextBrush", background, "SubtleBrush");
                Check("AccentTextBrush", background, "AccentSoftBrush");
                Check("SuccessTextBrush", background, "SuccessSoftBrush");
                Check("WarningTextBrush", background, "WarningSoftBrush");
                Check("DangerBrush", background, "DangerSoftBrush");
                Check("FocusBrush", background, minimum: 3);
            }
        }
    }

    [AvaloniaFact]
    public async Task OpeningVersionMenuDoesNotToggleTheAppAndClosingKeepsSearch()
    {
        var window = Track(CreateWindow("ru-RU", 680));
        var vm = window.ViewModel;
        vm.TransferNowCommand.Execute(null);
        await Until(() => vm.Source?.IsReady == true);
        await vm.PrimaryCommand.ExecuteAsync(null);
        await Until(() => vm.Apps.ShowList);
        vm.Apps.SearchText = "417281773";
        window.UpdateLayout();
        var app = Assert.Single(vm.Apps.Visible);
        var button = window.GetVisualDescendants().OfType<Button>().Single(b =>
            ReferenceEquals(b.DataContext, app) && b.Flyout is Flyout);
        Assert.True(button.Focus());
        SendShortcut(window, PhysicalKey.Space);
        await Until(() => app.IsVersionsOpen);
        Assert.False(app.IsSelected);
        await Until(() => !app.IsLoadingVersions);
        Assert.NotEmpty(app.Versions);
        var menu = Assert.IsType<Flyout>(button.Flyout);
        var picker = Assert.IsType<StackPanel>(menu.Content);
        var build = picker.GetVisualDescendants().OfType<Button>().First(b => ReferenceEquals(b.Command, app.PinVersionCommand));
        Assert.Contains(app.Versions[0].ExternalVersionId, AutomationProperties.GetHelpText(build));
        Assert.True(build.Focus());
        SendShortcut(window, PhysicalKey.Space);
        await Until(() => !app.IsVersionsOpen);
        Assert.False(app.IsSelected);
        Assert.True(app.HasPinned);
        Assert.Equal("417281773", vm.Apps.SearchText);
        window.Close();
    }

    [AvaloniaFact]
    public async Task SettingsShortcutAndBackWorkWithTheNativeTabs()
    {
        var window = Track(CreateWindow("ru-RU"));
        var vm = window.ViewModel;
        await vm.Account.RefreshAsync();
        vm.TransferNowCommand.Execute(null);
        SendShortcut(window, PhysicalKey.Comma, RawInputModifiers.Control);
        await Until(() => window.OwnedWindows.OfType<SettingsWindow>().Any());
        var settings = window.OwnedWindows.OfType<SettingsWindow>().Single();
        try
        {
            var tabs = settings.FindControl<TabControl>("Sections")!;
            Assert.True(Assert.IsType<TabItem>(tabs.Items[0]).Focus());
            SendShortcut(settings, PhysicalKey.ArrowRight);
            Assert.Equal(1, tabs.SelectedIndex);
            SendShortcut(settings, PhysicalKey.ArrowLeft);
            Assert.Equal(0, tabs.SelectedIndex);
            Assert.True(settings.FindControl<ComboBox>("ThemeBox")!.Focus());
            SendShortcut(settings, PhysicalKey.Tab, RawInputModifiers.Control);
            Assert.Equal(1, tabs.SelectedIndex);
            SendShortcut(settings, PhysicalKey.Tab, RawInputModifiers.Control | RawInputModifiers.Shift);
            Assert.Equal(0, tabs.SelectedIndex);
            SendShortcut(settings, PhysicalKey.Escape);
            await Until(() => !settings.IsVisible);
            SendShortcut(window, PhysicalKey.ArrowLeft, RawInputModifiers.Alt);
            Assert.True(vm.IsStartStep);
        }
        finally
        {
            if (settings.IsVisible) settings.Close();
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TransferProgressUsesPercentAndOnlyProblemsFiltersThePresentation()
    {
        var window = Track(CreateWindow("ru-RU", 680));
        var vm = window.ViewModel;
        vm.TransferNowCommand.Execute(null);
        vm.Step = WizardStep.Install;
        var queue = vm.Install;
        queue.State = InstallState.Running;
        var app = new InstalledApp("demo.one", "One", "1.0", null, 100, null, null, null, null);
        queue.Items.Add(new TransferItemViewModel(app, null) { Stage = TransferStage.Completed });
        queue.Items.Add(new TransferItemViewModel(app with { Name = "Two", BundleId = "demo.two" }, null)
        { Stage = TransferStage.Downloading, Fraction = 0.4 });
        queue.CompletedCount = 1;
        queue.OverallProgress = 46;
        window.UpdateLayout();
        var step = window.GetVisualDescendants().OfType<InstallStepView>().Single();
        var bar = step.FindControl<ProgressBar>("OverallBar")!;
        Assert.True(bar.IsEffectivelyVisible);
        Assert.Equal(0.46, bar.Value / bar.Maximum, 3);
        Assert.Equal("46%", queue.PercentText);

        queue.Items[1].Apply(new TransferUpdate(TransferStage.Failed, Failure: TransferFailure.Network,
            Detail: "private@example.com"));
        queue.FailedCount = 1;
        queue.State = InstallState.Finished;
        window.UpdateLayout();
        var toggle = step.FindControl<Button>("ProblemsButton")!;
        Assert.True(toggle.IsEffectivelyVisible);
        Assert.True(toggle.Focus());
        SendShortcut(window, PhysicalKey.Space);
        var list = step.FindControl<ListBox>("ResultsList")!;
        Assert.Equal(1, list.ItemCount);
        Assert.Same(queue.Items[1], list.Items[0]);
        Assert.Equal(2, queue.Items.Count);
        Assert.Equal(1, queue.RetryableCount);
        Assert.False(bar.IsEffectivelyVisible);
        Assert.Equal(Loc.Get("Advice_Network"), queue.Items[1].NextStep);
        Assert.DoesNotContain(step.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("private@") == true);
        SendShortcut(window, PhysicalKey.Space);
        Assert.Equal(2, list.ItemCount);
        window.Close();
    }

    [AvaloniaFact]
    public async Task ArrowKeysMoveBetweenSearchAndResultsWithoutChangingTheSelection()
    {
        var window = Track(CreateWindow("ru-RU", 680));
        var vm = window.ViewModel;
        vm.TransferNowCommand.Execute(null);
        await Until(() => vm.Source?.IsReady == true);
        await vm.PrimaryCommand.ExecuteAsync(null);
        await Until(() => vm.Apps.ShowList);
        window.UpdateLayout();
        var step = window.GetVisualDescendants().OfType<AppsStepView>().Single();
        var search = step.FindControl<TextBox>("SearchBox")!;
        Assert.True(search.Focus());
        var unrelatedNotifications = 0;
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(vm.ReviewApps) or nameof(vm.DeviceStepTitle)) unrelatedNotifications++;
        };
        window.KeyTextInput("!555");
        Assert.True(vm.AppList.ShowNoMatches);
        SendShortcut(window, PhysicalKey.Escape);
        Assert.Equal(0, unrelatedNotifications);
        Assert.True(vm.AppList.Visible.Count > 1);
        SendShortcut(window, PhysicalKey.ArrowDown);
        var first = vm.AppList.Visible[0];
        var second = vm.AppList.Visible[1];
        bool Focused(AppItemViewModel row) => step.GetVisualDescendants().OfType<ToggleButton>()
            .Any(c => ReferenceEquals(c.DataContext, row) && c.IsFocused);
        Assert.True(Focused(first));
        SendShortcut(window, PhysicalKey.ArrowDown);
        Assert.True(Focused(second));
        Assert.False(vm.AppList.HasSelection);
        SendShortcut(window, PhysicalKey.Space);
        Assert.True(second.IsSelected);
        Assert.Equal(1, vm.AppList.SelectedCount);
        SendShortcut(window, PhysicalKey.ArrowUp);
        SendShortcut(window, PhysicalKey.ArrowUp);
        Assert.True(search.IsFocused);

        var marked = step.FindControl<Button>("MarkedOnly")!;
        Assert.True(marked.IsEffectivelyEnabled);
        Assert.True(marked.Focus());
        SendShortcut(window, PhysicalKey.Space);
        Assert.Same(second, Assert.Single(vm.AppList.Visible));
        Assert.True(vm.IsAppsStep);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false, "ru-RU")]
    [InlineData(true, "en-US")]
    public async Task StopConfirmationDefaultsToTheSafeAction(bool saving, string language)
    {
        var window = Track(CreateWindow(language));
        var result = MessageWindow.ConfirmAsync(window, saving);
        var dialog = Assert.Single(window.OwnedWindows.OfType<MessageWindow>());
        try
        {
            var keep = dialog.FindControl<Button>("ContinueButton")!;
            await Until(() => keep.IsFocused);
            Assert.Equal(Loc.Get(saving ? "Close_SaveContinue" : "Close_Continue"), keep.Content);
            Assert.False(dialog.FindControl<Button>("ConfirmButton")!.IsDefault);
            AssertVisibleTextWithinWindow(dialog);
            SendShortcut(dialog, saving ? PhysicalKey.Enter : PhysicalKey.Escape);
            await Until(() => result.IsCompleted);
            Assert.False(await result);
        }
        finally
        {
            if (dialog.IsVisible) dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("ru-RU")]
    [InlineData("en-US")]
    public async Task CompactSettingsKeepTheSectionAndApplyMotionImmediately(string language)
    {
        var window = Track(CreateWindow(language));
        var vm = window.ViewModel;
        var dialog = new SettingsWindow(vm) { Width = 480, Height = 470 };
        var done = dialog.ShowDialog(window);
        try
        {
            var tabs = dialog.FindControl<TabControl>("Sections")!;
            var motion = dialog.GetVisualDescendants().OfType<ToggleSwitch>()
                .Single(t => AutomationProperties.GetName(t) == Loc.Get("Settings_ReduceMotion"));
            motion.IsChecked = true;
            Assert.True(vm.Services.Settings.Current.ReduceMotion);
            Assert.False(vm.ShowDiscoveryPulse);
            for (var section = 0; section < 3; section++)
            {
                tabs.SelectedIndex = section;
                dialog.UpdateLayout();
                AssertVisibleTextWithinWindow(dialog);
            }
            var check = dialog.FindControl<Button>("CheckButton")!;
            Assert.True(check.Focus());
            SendShortcut(dialog, PhysicalKey.Space);
            Assert.Equal(Loc.Get("Settings_DemoUpdates"), vm.UpdateStatusText);
            SendShortcut(dialog, PhysicalKey.Escape);
            await Until(() => done.IsCompleted);
            Assert.True(vm.ReduceMotion);
        }
        finally
        {
            if (dialog.IsVisible) dialog.Close();
            window.Close();
        }
    }
}
