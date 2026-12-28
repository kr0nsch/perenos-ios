using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Shapes = Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Perenos.Core;
using Perenos.Core.Devices;
using Perenos.Core.Transfer;
using Perenos.Services;
using Perenos.ViewModels;
using Perenos.Views;

[assembly: AvaloniaTestApplication(typeof(Perenos.Ui.Tests.TestAppBuilder))]

namespace Perenos.Ui.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp()
    {
        Environment.SetEnvironmentVariable("PERENOS_DEMO", "1");
        var builder = AppBuilder.Configure<App>();
        if (Environment.GetEnvironmentVariable("PERENOS_UI_CAPTURES") is { Length: > 0 })
            return builder.UseSkia().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
        return builder.UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }
}

public sealed partial class AppBuilderTests : IDisposable
{
    private readonly List<MainWindow> _windows = [];
    [AvaloniaFact]
    public async Task AppRowShowsSelectionWithoutCoveringTheIcon()
    {
        var window = Track(CreateWindow("en-US"));
        var vm = window.ViewModel;
        vm.TransferNowCommand.Execute(null);
        await Until(() => vm.Source?.IsReady == true);
        await vm.PrimaryCommand.ExecuteAsync(null);
        await Until(() => vm.Apps.LoadedFromUdid is not null);
        vm.Apps.SearchText = "Авито";
        var app = Assert.Single(vm.AppList.Visible);
        ToggleButton? toggle = null;
        await Until(() =>
        {
            window.UpdateLayout();
            toggle = window.GetVisualDescendants().OfType<ToggleButton>().FirstOrDefault(button => ReferenceEquals(button.DataContext, app));
            return toggle is not null;
        });

        toggle!.IsChecked = true;
        await Until(() => vm.IsPrimaryEnabled);

        Assert.True(app.IsSelected);
        Assert.True(toggle.IsChecked);
        Assert.Equal(1, vm.AppList.SelectedCount);
        var indicator = toggle.GetVisualDescendants().OfType<Border>().First(border => border.Width == 24 && border.Height == 24);
        var icon = toggle.GetVisualDescendants().OfType<Border>().First(border => border.Width == 44 && border.Height == 44);
        Assert.True(indicator.Bounds.Right <= icon.Bounds.Left);
        Assert.True(Assert.Single(indicator.GetVisualChildren().OfType<Border>()).IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public async Task PrimaryActionTextUsesOnAccentForeground()
    {
        var window = Track(CreateWindow("en-US"));
        var vm = window.ViewModel;
        vm.TransferNowCommand.Execute(null);
        await Until(() => vm.Source?.IsReady == true);
        await vm.PrimaryCommand.ExecuteAsync(null);
        await Until(() => vm.Apps.LoadedFromUdid is not null);
        var app = vm.AppList.Visible.First();
        app.IsSelected = true;
        await Until(() => vm.IsPrimaryEnabled);
        window.UpdateLayout();

        var primary = window.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("primary"));
        var label = primary.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == vm.PrimaryText);
        var icon = primary.GetVisualDescendants().OfType<PathIcon>().Single(path => path.Classes.Contains("on-accent"));
        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            Application.Current!.RequestedThemeVariant = theme;
            window.UpdateLayout();
            var background = Assert.IsType<SolidColorBrush>(primary.Background).Color;
            var foreground = Assert.IsType<SolidColorBrush>(label.Foreground).Color;
            Assert.Equal(Assert.IsType<SolidColorBrush>(icon.Foreground).Color, foreground);
            Assert.True(Contrast(background, foreground) >= 4.5,
                $"{theme} primary action contrast is {Contrast(background, foreground):F2}:1.");
        }
        window.Close();
    }

    [AvaloniaFact]
    public void InstallSubtitleTracksItemsAddedWhileRunning()
    {
        var window = Track(CreateWindow("en-US"));
        var vm = window.ViewModel;
        vm.TransferNowCommand.Execute(null);
        vm.Step = WizardStep.Install;
        vm.Install.State = InstallState.Running;
        window.UpdateLayout();
        var subtitle = window.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Text == vm.InstallSubtitle);
        Assert.Contains("0 of 0", subtitle.Text);

        var app = new InstalledApp("demo.cloudy", "Cloudy", "1.0", null, 100, null, null, null, null);
        vm.Install.Items.Add(new TransferItemViewModel(app, null));
        window.UpdateLayout();

        Assert.Contains("0 of 1", vm.InstallSubtitle);
        Assert.Equal(vm.InstallSubtitle, subtitle.Text);
        window.Close();
    }

    [AvaloniaFact]
    public async Task ResumeFromTheLibraryShowsSignInAndSavesTheInterruptedApp()
    {
        var window = Track(CreateWindow("en-US"));
        var vm = window.ViewModel;
        var folder = vm.Services.DownloadDirectory;
        var staging = Directory.CreateDirectory(Path.Combine(folder, TransferRunner.StagingFolderName)).FullName;
        var target = Path.Combine(staging, "interrupted.ipa");
        await File.WriteAllTextAsync(target + ".tmp", "partial");
        DownloadJournal.Record(folder, new PendingDownload(417281773, "ru.avito.app", "Avito", "3.3.1", "8001000", target));

        await vm.Account.RefreshAsync();
        await vm.TransferLaterCommand.ExecuteAsync(null);
        window.UpdateLayout();
        var resume = window.GetVisualDescendants().OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == Loc.Get("Later_Resume"));
        Assert.True(resume.IsVisible);
        Assert.Same(vm.ResumePendingCommand, resume.Command);
        await vm.ResumePendingCommand.ExecuteAsync(null);

        Assert.Equal(WizardStep.Install, vm.Step);
        Assert.True(vm.ShowSignInPanel);
        Assert.Equal(1, vm.StepCount);
        Assert.True(File.Exists(target + ".tmp"));

        await SignInToDemoAsync(vm.Account);
        Assert.True(vm.IsPrimaryEnabled);

        await vm.PrimaryCommand.ExecuteAsync(null);

        Assert.Equal(1, vm.Install.CompletedCount);
        Assert.True(vm.Library.HasApps);
        Assert.False(vm.HasPendingDownloads);
        Assert.False(File.Exists(target + ".tmp"));
        await vm.PrimaryCommand.ExecuteAsync(null);
        Assert.Equal(WizardStep.Later, vm.Step);
        window.Close();
    }

    [AvaloniaFact]
    public async Task RestoreSelectionCanBeSavedAsIpaAndReturnsToRestoreResults()
    {
        var window = Track(CreateWindow("en-US"));
        var vm = window.ViewModel;
        await vm.Account.RefreshAsync();
        await SignInToDemoAsync(vm.Account);
        vm.RestoreAppsCommand.Execute(null);
        await Until(() => vm.Source?.IsReady == true);
        await vm.PrimaryCommand.ExecuteAsync(null);
        window.UpdateLayout();

        var save = window.GetVisualDescendants().OfType<Button>()
            .Single(button => ReferenceEquals(button.Command, vm.SaveRestoreAppsCommand));
        Assert.True(save.IsVisible);
        Assert.False(save.IsEffectivelyEnabled);
        var app = Assert.Single(vm.Restore.Visible, item => item.App.BundleId == "ru.sberbank.online");
        app.IsSelected = true;
        Assert.True(save.IsEffectivelyEnabled);
        vm.SaveRestoreAppsCommand.Execute(null);

        Assert.Equal(WizardStep.Install, vm.Step);
        Assert.Equal(NavigationSection.Restore, vm.NavigationSection);
        Assert.Equal(Loc.Get("Restore_SaveIpa"), vm.PrimaryText);
        Assert.True(vm.ShowSummaryFolder);
        vm.BackCommand.Execute(null);
        Assert.Equal(WizardStep.Apps, vm.Step);
        Assert.True(app.IsSelected);
        vm.SaveRestoreAppsCommand.Execute(null);

        var run = vm.PrimaryCommand.ExecuteAsync(null);
        await Until(() => vm.Install.Items.Any(item => item.Stage == TransferStage.Downloading));
        await vm.PrimaryCommand.ExecuteAsync(null);
        await run;
        Assert.True(vm.Install.WasCanceled);
        await vm.SecondaryCommand.ExecuteAsync(null);
        Assert.Equal(1, vm.Install.CompletedCount);
        Assert.Contains(vm.Library.Scan.Apps, saved => saved.BundleId == app.App.BundleId);
        await vm.PrimaryCommand.ExecuteAsync(null);

        Assert.Equal(Flow.Restore, vm.Flow);
        Assert.Equal(WizardStep.Apps, vm.Step);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SwitchingPurchasersRequiresANewRestoreSelection(bool saveToLibrary)
    {
        var window = Track(CreateWindow("en-US"));
        var vm = window.ViewModel;
        await vm.Account.RefreshAsync();
        await SignInToDemoAsync(vm.Account);
        vm.RestoreAppsCommand.Execute(null);
        await Until(() => vm.Source?.IsReady == true);
        await vm.PrimaryCommand.ExecuteAsync(null);
        var app = vm.Restore.Visible.First();
        app.IsSelected = true;
        if (saveToLibrary)
            vm.SaveRestoreAppsCommand.Execute(null);
        else
            await vm.PrimaryCommand.ExecuteAsync(null);

        Assert.Equal(WizardStep.Install, vm.Step);
        await vm.Account.SignOutCommand.ExecuteAsync(null);
        Assert.True(vm.ShowSignInPanel);
        await SignInToDemoAsync(vm.Account, "another@example.com");
        await Until(() => vm.Restore.ShowList && !vm.Restore.IsLoading);

        Assert.Equal(Flow.Restore, vm.Flow);
        Assert.Equal(WizardStep.Apps, vm.Step);
        Assert.NotEmpty(vm.Restore.Visible);
        Assert.DoesNotContain(app, vm.Restore.Visible);
        Assert.False(vm.Restore.HasSelection);
        Assert.False(vm.IsPrimaryEnabled);
        Assert.False(vm.SaveRestoreAppsCommand.CanExecute(null));
        window.Close();
    }

    [AvaloniaFact]
    public void TitleBarKeepsSettingsAndCaptionsAtCompactWidth()
    {
        var window = Track(CreateWindow("en-US", 820));
        window.UpdateLayout();

        var titleBar = window.FindControl<Grid>("TitleBar")!;
        Assert.True(titleBar.IsVisible);
        var settings = window.GetVisualDescendants().OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == Loc.Get("Settings_Button"));
        Assert.True(settings.IsVisible);
        var close = window.GetVisualDescendants().OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == Loc.Get("Window_Close"));
        Assert.True(close.IsVisible);
        AssertVisibleTextWithinWindow(window);
        window.Close();
    }

    [AvaloniaFact]
    public void StartScreenOffersCenteredSignInWhenSignedOut()
    {
        var window = Track(CreateWindow("ru-RU"));
        window.UpdateLayout();

        var signIn = window.GetVisualDescendants().OfType<Button>()
            .Single(button => AutomationProperties.GetName(button) == Loc.Get("Account_SignInButton"));
        Assert.True(signIn.IsVisible);
        var center = signIn.TranslatePoint(new Point(signIn.Bounds.Width / 2, 0), window);
        Assert.NotNull(center);
        Assert.True(Math.Abs(center.Value.X - window.Bounds.Width / 2) < 40, "Sign-in button is not centered.");
        window.Close();
    }

    [AvaloniaFact]
    public void TitleBarBrandFitsWithoutTheLongTagline()
    {
        var window = Track(CreateWindow("ru-RU"));
        window.UpdateLayout();
        var titleBar = window.FindControl<Grid>("TitleBar")!;
        Assert.True(titleBar.IsVisible);
        Assert.DoesNotContain(titleBar.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == Loc.Get("Shell_Tagline"));
        var brand = titleBar.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Text == Loc.Get("App_Name"));
        var right = brand.TranslatePoint(new Point(brand.Bounds.Width, 0), titleBar);
        Assert.NotNull(right);
        Assert.True(right.Value.X <= titleBar.Bounds.Width - titleBar.Margin.Right);
        window.Close();
    }

    [AvaloniaFact]
    public void CheckedRadioButtonShowsAccentRingInBothThemes()
    {
        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            var window = new Window { Width = 300, Height = 200, RequestedThemeVariant = theme };
            try
            {
                var radio = new RadioButton { IsChecked = true, Content = "Latest" };
                window.Content = radio;
                window.Show();
                window.UpdateLayout();

                var ring = radio.GetVisualDescendants().OfType<Shapes.Ellipse>().Single(e => e.Name == "CheckOuterEllipse");
                Assert.Equal(1, ring.Opacity);
                var fill = Assert.IsType<SolidColorBrush>(ring.Fill);
                Assert.True(fill.Color.A > 0, $"Checked radio ring is transparent in {theme}.");
                var glyph = radio.GetVisualDescendants().OfType<Shapes.Ellipse>().Single(e => e.Name == "CheckGlyph");
                Assert.Equal(1, glyph.Opacity);
            }
            finally
            {
                window.Close();
            }
        }
    }

    [AvaloniaFact]
    public void CompactStartContentCanBeScrolledToRequirements()
    {
        var window = Track(CreateWindow("ru-RU"));
        window.Width = 820;
        window.Height = 640;
        window.UpdateLayout();
        var scroller = window.GetVisualDescendants().OfType<ScrollViewer>()
            .Single(scroll => scroll.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text == Loc.Get("Shell_Requirements")));
        var requirements = window.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Text == Loc.Get("Shell_Requirements"));
        var footer = window.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => text.Text == window.ViewModel.FooterHint);

        scroller.Offset = new Vector(0, scroller.Extent.Height);
        window.UpdateLayout();
        var requirementBounds = BoundsIn(requirements, window);
        var footerBounds = BoundsIn(footer, window);
        Assert.True(requirementBounds.Bottom <= footerBounds.Top,
            $"Requirements end at {requirementBounds.Bottom}, footer starts at {footerBounds.Top}.");
        AssertVisibleTextWithinWindow(window);
        window.Close();
    }

    [AvaloniaFact]
    public async Task RussianDeviceAndAppListsFitCompactWindow()
    {
        var window = Track(CreateWindow("ru-RU"));
        window.Width = 820;
        window.Height = 640;
        var vm = window.ViewModel;
        vm.TransferNowCommand.Execute(null);
        await Until(() => vm.Source?.IsReady == true);
        window.UpdateLayout();
        AssertVisibleTextWithinWindow(window);
        var deviceProgressBars = window.GetVisualDescendants().OfType<ProgressBar>()
            .Where(progress => progress.IsIndeterminate && progress.GetVisualAncestors().OfType<Button>().Any())
            .ToList();
        Assert.NotEmpty(deviceProgressBars);
        Assert.Contains(deviceProgressBars, progress => progress.Bounds.Width == 36);
        Assert.All(deviceProgressBars, progress =>
        {
            Assert.Equal(36, progress.Width);
            Assert.True((!progress.IsVisible && progress.Bounds.Width == 0) || progress.Bounds.Width == 36,
                $"Bounds={progress.Bounds.Width}; Width={progress.Width}; MinWidth={progress.MinWidth}");
        });

        await vm.PrimaryCommand.ExecuteAsync(null);
        await Until(() => vm.Apps.LoadedFromUdid is not null);
        window.UpdateLayout();
        Assert.NotEmpty(vm.AppList.Visible);
        AssertVisibleTextWithinWindow(window);
        var list = window.GetVisualDescendants().OfType<ListBox>()
            .Single(box => ReferenceEquals(box.ItemsSource, vm.AppList.Visible));
        var listBottom = list.TranslatePoint(new Point(0, list.Bounds.Height), window)!.Value.Y;
        var footnote = window.GetVisualDescendants().OfType<TextBlock>()
            .FirstOrDefault(text => text.IsVisible && vm.AppList.Footnote.Length > 0 && text.Text == vm.AppList.Footnote);
        if (footnote is not null)
        {
            var footnoteTop = footnote.TranslatePoint(new Point(0, 0), window)!.Value.Y;
            Assert.True(footnoteTop >= listBottom - 1, "App list overflows its card into the footnote.");
        }
        else
        {
            Assert.True(listBottom <= window.Bounds.Height, "App list overflows the window.");
        }
        window.Close();
    }

    [AvaloniaFact]
    public void RussianSettingsFitTheirWindow()
    {
        var window = Track(CreateWindow("ru-RU"));
        var settings = new SettingsWindow(window.ViewModel);
        settings.Show();
        settings.UpdateLayout();
        AssertVisibleTextWithinWindow(settings);
        settings.Close();
        window.Close();
    }

    [AvaloniaFact]
    public async Task DisabledPrimaryActionTextRemainsReadableInBothThemes()
    {
        var window = Track(CreateWindow("ru-RU"));
        var vm = window.ViewModel;
        vm.TransferNowCommand.Execute(null);
        await Until(() => vm.Source?.IsReady == true);
        await vm.PrimaryCommand.ExecuteAsync(null);
        await Until(() => vm.Apps.LoadedFromUdid is not null);
        window.UpdateLayout();
        var primary = window.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("primary"));
        var label = primary.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == vm.PrimaryText);
        var icon = primary.GetVisualDescendants().OfType<PathIcon>().Single(path => path.Classes.Contains("on-accent"));
        AssertDisabledContrast(window, primary, label);
        Assert.Equal(Assert.IsType<SolidColorBrush>(label.Foreground).Color,
            Assert.IsType<SolidColorBrush>(icon.Foreground).Color);

        await vm.Account.RefreshAsync();
        var signIn = new SignInWindow(vm.Account);
        signIn.Show();
        var signInButton = signIn.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("primary"));
        await Until(() => !signInButton.IsEffectivelyEnabled);
        var signInLabel = signIn.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == vm.Account.SignInButtonText);
        AssertDisabledContrast(signIn, signInButton, signInLabel);
        signIn.Close();
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData("ru-RU", false, 520)]
    [InlineData("ru-RU", true, 440)]
    [InlineData("en-US", false, 440)]
    [InlineData("en-US", true, 520)]
    public async Task SignInFocusFrameKeepsClearOfTextLabelAndSeparator(string language, bool dark, int width)
    {
        var window = Track(CreateWindow(language));
        await window.ViewModel.Account.RefreshAsync();
        var previousTheme = Application.Current!.RequestedThemeVariant;
        var signIn = new SignInWindow(window.ViewModel.Account) { Width = width };
        try
        {
            Application.Current.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            signIn.Show();
            AssertSignInFieldSpacing(signIn, 2);
            window.ViewModel.Account.IsCodeRequired = true;
            AssertSignInFieldSpacing(signIn, 3);
        }
        finally
        {
            signIn.Close();
            Application.Current.RequestedThemeVariant = previousTheme;
            window.Close();
        }
    }

    private static void AssertSignInFieldSpacing(SignInWindow signIn, int expectedFields)
    {
        signIn.UpdateLayout();
        var fields = signIn.GetVisualDescendants().OfType<TextBox>().Where(field => field.IsEffectivelyVisible).ToList();
        Assert.Equal(expectedFields, fields.Count);
        var separators = signIn.GetVisualDescendants().OfType<Border>()
            .Where(border => border.IsEffectivelyVisible && border.Classes.Contains("separator"))
            .Select(border => BoundsIn(border, signIn)).ToList();
        Assert.Equal(expectedFields - 1, separators.Count);
        foreach (var field in fields)
        {
            var presenter = field.GetVisualDescendants().Single(part => part is Avalonia.Controls.Presenters.TextPresenter);
            var unfocusedText = BoundsIn(presenter, signIn);
            Assert.True(field.Focus());
            signIn.UpdateLayout();
            var border = field.GetVisualDescendants().OfType<Border>().Single(part => part.Name == "PART_BorderElement");
            var frame = BoundsIn(border, signIn);
            var text = BoundsIn(presenter, signIn);
            var row = Assert.IsType<Grid>(field.Parent);
            var label = BoundsIn(row.Children.OfType<TextBlock>().Single(), signIn);

            var card = field.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("card"));
            double inset = card.CornerRadius.TopRight - border.CornerRadius.TopRight;
            Assert.Equal(new CornerRadius(10), border.CornerRadius);
            Assert.Equal(inset, BoundsIn(card, signIn).Right - frame.Right);
            Assert.Equal(unfocusedText, text);
            Assert.True(border.BorderThickness.Left > 0, "The focused field has no visible frame.");
            Assert.True(text.Left - frame.Left - border.BorderThickness.Left >= 6, $"Frame {frame} is too close to text {text}.");
            Assert.True(frame.Left >= label.Right, $"Frame {frame} overlaps label {label}.");
            Assert.True(frame.Right <= signIn.Bounds.Width, $"Frame {frame} extends outside the window.");
            Assert.All(separators, separator =>
                Assert.True(frame.Bottom < separator.Top || frame.Top > separator.Bottom,
                    $"Frame {frame} touches or overlaps separator {separator}."));
        }
    }

    private static void AssertDisabledContrast(Window window, Button button, TextBlock label)
    {
        Assert.False(button.IsEffectivelyEnabled);
        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            Application.Current!.RequestedThemeVariant = theme;
            window.UpdateLayout();
            var foreground = Assert.IsType<SolidColorBrush>(label.Foreground).Color;
            var background = Assert.IsType<SolidColorBrush>(button.Background).Color;
            var surface = Assert.IsType<SolidColorBrush>(window.Background).Color;
            var effectiveBackground = Blend(background, surface, button.Opacity);
            var effectiveForeground = Blend(foreground, effectiveBackground, button.Opacity * label.Opacity);
            var contrast = Contrast(effectiveForeground, effectiveBackground);

            Assert.True(contrast >= 4.5, $"{theme} disabled primary contrast for '{label.Text}' is {contrast:F2}:1.");
        }
    }

    private static Color Blend(Color foreground, Color background, double opacity) => Color.FromRgb(
        (byte)Math.Round(foreground.R * opacity + background.R * (1 - opacity)),
        (byte)Math.Round(foreground.G * opacity + background.G * (1 - opacity)),
        (byte)Math.Round(foreground.B * opacity + background.B * (1 - opacity)));

    private static double Contrast(Color first, Color second)
    {
        var firstLuminance = Luminance(first);
        var secondLuminance = Luminance(second);
        return (Math.Max(firstLuminance, secondLuminance) + 0.05) / (Math.Min(firstLuminance, secondLuminance) + 0.05);
    }

    private static double Luminance(Color color)
    {
        static double Channel(byte value)
        {
            var normalized = value / 255.0;
            return normalized <= 0.04045 ? normalized / 12.92 : Math.Pow((normalized + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
    }

    private static Rect BoundsIn(Visual visual, Visual ancestor)
    {
        var origin = visual.TranslatePoint(default, ancestor);
        Assert.NotNull(origin);
        return new Rect(origin.Value, visual.Bounds.Size);
    }

    private static void AssertVisibleTextWithinWindow(Window window)
    {
        var viewport = new Rect(window.ClientSize);
        var controls = window.GetVisualDescendants().OfType<Control>().Where(control =>
            control.IsVisible && control.GetVisualAncestors().OfType<Visual>().All(ancestor => ancestor.IsVisible) &&
            (control is TextBlock text && !string.IsNullOrWhiteSpace(text.Text) || control is Button or TextBox or ComboBox));
        foreach (var control in controls)
        {
            var bounds = BoundsIn(control, window);
            if (bounds.Width <= 0 || bounds.Height <= 0)
                continue;
            var description = control is TextBlock text ? text.Text : control.Name ?? control.GetType().Name;
            Assert.True(bounds.Left >= -0.01 && bounds.Right <= viewport.Width + 0.01,
                $"'{description}' has horizontal bounds {bounds}, window width is {viewport.Width}.");
            var verticallyScrollable = control.GetVisualAncestors().OfType<ScrollViewer>()
                .Any(scroll => scroll.VerticalScrollBarVisibility != Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled);
            if (!verticallyScrollable)
                Assert.True(bounds.Top >= -0.01 && bounds.Bottom <= viewport.Height + 0.01,
                    $"'{description}' has vertical bounds {bounds}, window height is {viewport.Height}.");
        }
    }

    [AvaloniaFact]
    public async Task SettingsUpdateComputedTextAndTheme()
    {
        var window = Track(CreateWindow("ru-RU"));
        var vm = window.ViewModel;
        Assert.Contains("Выберите", vm.NowSubtitle);
        Assert.Equal($"{AppServices.Version} (сборка {AppServices.BuildNumber})", vm.VersionDisplay);
        var settings = new SettingsWindow(vm);
        settings.Show();
        var tabs = settings.FindControl<TabControl>("Sections")!;
        Assert.Contains(settings.GetVisualDescendants().OfType<ToggleSwitch>(),
            toggle => AutomationProperties.GetName(toggle) == Loc.Get("Settings_ReduceMotion"));
        tabs.SelectedIndex = 1;
        settings.UpdateLayout();
        var keepDownloads = settings.GetVisualDescendants().OfType<ToggleSwitch>()
            .Single(toggle => AutomationProperties.GetName(toggle) == Loc.Get("Options_Keep"));
        Assert.Equal(Loc.Get("Options_Keep"), AutomationProperties.GetName(keepDownloads));
        tabs.SelectedIndex = 2;
        settings.UpdateLayout();
        Assert.Contains(settings.GetVisualDescendants().OfType<ToggleSwitch>(),
            toggle => AutomationProperties.GetName(toggle) == Loc.Get("Settings_AutoUpdate"));
        tabs.SelectedIndex = 0;
        settings.UpdateLayout();
        settings.FindControl<ComboBox>("ThemeBox")!.SelectedIndex = (int)ThemePreference.Dark;
        settings.FindControl<ComboBox>("LanguageBox")!.SelectedIndex = 1;
        await Until(() => vm.NowSubtitle.StartsWith("Choose apps", StringComparison.Ordinal));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Home", vm.NavigationTitle);
        Assert.Equal($"{AppServices.Version} (build {AppServices.BuildNumber})", vm.VersionDisplay);
        Assert.Equal(ThemeVariant.Dark, Application.Current!.RequestedThemeVariant);
        var text = window.GetVisualDescendants().OfType<TextBlock>()
            .First(block => block.Text?.StartsWith("Choose apps on your old", StringComparison.Ordinal) == true);
        Assert.Equal(vm.NowSubtitle, text.Text);
        Assert.DoesNotContain("Выберите", text.Text);
        Assert.True(settings.IsVisible);
        Assert.Equal(0, tabs.SelectedIndex);
        Assert.Equal("General", Assert.IsType<TabItem>(tabs.Items[0]).Header);
        settings.Close();
        window.Close();
    }

    [AvaloniaFact]
    public async Task VersionFlyoutOpenStateTracksTheRowBothWays()
    {
        var window = Track(CreateWindow("en-US"));
        var vm = window.ViewModel;
        vm.TransferNowCommand.Execute(null);
        await Until(() => vm.Source?.IsReady == true);
        await vm.PrimaryCommand.ExecuteAsync(null);
        await Until(() => vm.Apps.LoadedFromUdid is not null);
        var app = vm.AppList.Visible.First();
        Button? versionButton = null;
        await Until(() =>
        {
            window.UpdateLayout();
            versionButton = window.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(button => ReferenceEquals(button.DataContext, app)
                    && button.Classes.Contains("link")
                    && Equals(button.Content, Loc.Get("Restore_VersionButton")));
            return versionButton is not null;
        });

        var flyout = Assert.IsType<Flyout>(versionButton!.Flyout);
        Assert.Same(vm.Restore.LoadVersionsCommand, versionButton.Command);
        Assert.Same(app, versionButton.CommandParameter);
        await vm.Restore.LoadVersionsCommand.ExecuteAsync(app);
        Assert.Equal(3, app.Versions.Count);
        flyout.ShowAt(versionButton);
        Dispatcher.UIThread.RunJobs();
        Assert.True(app.IsVersionsOpen);

        var picker = Assert.IsType<StackPanel>(flyout.Content);
        var pin = picker.GetVisualDescendants().OfType<Button>()
            .First(button => ReferenceEquals(button.DataContext, app.Versions[1]));
        Assert.Same(app.PinVersionCommand, pin.Command);
        pin.Command!.Execute(pin.CommandParameter);
        Dispatcher.UIThread.RunJobs();
        Assert.True(app.HasPinned);
        Assert.Contains(app.Versions[1].ExternalVersionId, app.PinnedText);
        Assert.False(flyout.IsOpen);
        Assert.False(app.IsVersionsOpen);
        flyout.ShowAt(versionButton);
        Dispatcher.UIThread.RunJobs();
        var reset = picker.GetVisualDescendants().OfType<Button>().Single(button => ReferenceEquals(button.Command, app.UnpinVersionCommand));
        Assert.True(reset.IsVisible);
        reset.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(app.HasPinned);
        Assert.False(app.IsVersionsOpen);
        window.Close();
    }

    [AvaloniaFact]
    public async Task UpdatesWaitForTheHomeScreenAndDismissedCredentials()
    {
        var window = Track(CreateWindow("en-US"));
        var vm = window.ViewModel;
        await vm.Account.RefreshAsync();
        vm.AutoUpdateEnabled = true;
        Assert.False(vm.IsUpdateDeferred);
        await vm.RunDialogAsync(async () =>
        {
            var dialog = new SignInWindow(vm.Account);
            dialog.Show();
            Assert.True(vm.IsUpdateDeferred);
            vm.Account.InputEmail = "demo@example.com";
            vm.Account.InputPassword = "private";
            await vm.Account.SignInCommand.ExecuteAsync(null);
            Assert.True(vm.Account.IsCodeRequired);
            vm.Account.InputCode = "123456";
            dialog.Close();
        });
        Assert.Empty(vm.Account.InputPassword);
        Assert.Empty(vm.Account.InputCode);
        Assert.False(vm.IsUpdateDeferred);
        vm.RestoreAppsCommand.Execute(null);
        Assert.True(vm.IsUpdateDeferred);
        vm.BackCommand.Execute(null);
        Assert.False(vm.IsUpdateDeferred);
        vm.AutoUpdateEnabled = false;
        Assert.True(vm.IsUpdateDeferred);
        vm.AutoUpdateEnabled = true;
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ApplicationSearchShortcutsWorkFromListAndFooter(bool startFromList)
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
        var refresh = step.GetVisualDescendants().OfType<Button>()
            .Single(button => ReferenceEquals(button.Command, vm.RetryAppsCommand) && button.IsEffectivelyVisible);
        var back = window.GetVisualDescendants().OfType<Button>()
            .Single(button => ReferenceEquals(button.Command, vm.BackCommand) && button.IsEffectivelyVisible);
        var first = vm.AppList.Visible[0];
        first.IsSelected = true;
        Assert.True((startFromList ? refresh : back).Focus());

        SendShortcut(window, PhysicalKey.F, RawInputModifiers.Control);
        Assert.True(search.IsFocused);
        window.KeyTextInput("no-match-42-qa");
        await Until(() => vm.AppList.ShowNoMatches);
        SendShortcut(window, PhysicalKey.Enter);
        Assert.True(vm.IsAppsStep);
        SendShortcut(window, PhysicalKey.Escape);
        await Until(() => vm.AppList.ShowList && !vm.AppList.ShowNoMatches);
        Assert.Empty(vm.AppList.SearchText);
        Assert.True(first.IsSelected);
        Assert.True(back.Focus());
        SendShortcut(window, PhysicalKey.F5);
        await Until(() => vm.Apps.ShowList && !ReferenceEquals(first, vm.AppList.Visible[0]));
        Assert.True(vm.IsAppsStep);
        Assert.Equal(1, vm.AppList.SelectedCount);
        window.Close();
    }

    private static void SendShortcut(Window window, PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPressQwerty(key, modifiers);
        // Escape and Enter may close a modal before KeyUp can reach its platform window.
        if (window.IsVisible) window.KeyReleaseQwerty(key, modifiers);
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public async Task RestorationFiltersAndRefreshKeepTheExactChoicesAtCompactWidth()
    {
        var window = Track(CreateWindow("ru-RU", 680));
        window.Height = 600;
        var vm = window.ViewModel;
        await vm.Account.RefreshAsync();
        await SignInToDemoAsync(vm.Account);
        vm.RestoreAppsCommand.Execute(null);
        await Until(() => vm.Source?.IsReady == true);
        await vm.PrimaryCommand.ExecuteAsync(null);
        var list = vm.Restore;
        window.UpdateLayout();
        AssertVisibleTextWithinWindow(window);
        var filters = window.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("scope")).ToList();
        Assert.Equal(4, filters.Count);
        Assert.All(filters, button => Assert.True(button.IsEffectivelyVisible && button.Bounds.Width > 80));
        Assert.True(list.ShowAll);
        var purchase = list.Visible.First();
        Assert.True(purchase.Restore!.InPurchaseHistory);
        purchase.IsSelected = true;
        await Until(() => purchase.HasIcon);
        await CaptureDemoAsync(window, "restore-compact-ru");
        list.SearchText = "вк";
        window.UpdateLayout();
        var narrow = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "NarrowService");
        Assert.True(narrow.IsEffectivelyVisible && narrow.Focus());
        SendShortcut(window, PhysicalKey.Space);
        await Until(() => list.OnlyService);
        window.UpdateLayout();
        AssertVisibleTextWithinWindow(window);
        Assert.All(list.Visible, row => Assert.Equal("ВКонтакте", row.Restore?.ServiceFamily));
        await CaptureDemoAsync(window, "vk-compact-ru");
        list.SearchText = "";
        window.UpdateLayout();
        Assert.False(list.OnlyService);

        void Choose(RestoreFilter filter)
        {
            var button = filters.Single(b => Equals(b.CommandParameter, filter));
            Assert.Same(list.SetFilterCommand, button.Command);
            button.Command!.Execute(button.CommandParameter);
            window.UpdateLayout();
            Assert.Contains("active", button.Classes);
        }

        Choose(RestoreFilter.Catalog);
        Assert.All(list.Visible, item => Assert.False(item.Restore!.InPurchaseHistory));
        Assert.NotEmpty(list.Visible);
        Assert.Contains("Скрыто", vm.FooterHint);
        var candidate = list.Visible.First();
        list.SearchText = $"https://apps.apple.com/app/id{candidate.App.AppStoreId}";
        list.ToggleSelectAllCommand.Execute(null);
        Assert.Equal(2, list.SelectedCount);
        Choose(RestoreFilter.Selected);
        Assert.Equal(2, list.VisibleCount);
        var selected = list.SelectedApps.Select(app => app.PackageKey).ToList();
        await vm.RetryAppsCommand.ExecuteAsync(null);
        Assert.DoesNotContain(purchase, list.Visible);
        Assert.Equal(selected, list.SelectedApps.Select(app => app.PackageKey));
        Assert.True(vm.IsPrimaryEnabled);
        Assert.True(vm.SaveRestoreAppsCommand.CanExecute(null));
        vm.SaveRestoreAppsCommand.Execute(null);
        Assert.Equal(Loc.Format("Summary_RestoreSources", 1, 1), vm.SummaryFrom);
        Assert.Equal(Loc.Get("Restore_CatalogFootnote"), vm.InstallFootnote);
        Assert.Equal(Loc.Get("Restore_ReviewSubtitle"), vm.InstallSubtitle);
        Assert.False(vm.CanSwitchAccount);
        vm.BackCommand.Execute(null);
        await vm.PrimaryCommand.ExecuteAsync(null);
        Assert.Equal(Loc.Format("Summary_RestoreSources", 1, 1), vm.SummaryFrom);
        Assert.Equal(Loc.Get("Restore_CatalogFootnote"), vm.InstallFootnote);
        // Both navigation commands above can finish synchronously, before the next layout pass.
        window.UpdateLayout();
        AssertVisibleTextWithinWindow(window);
        await CaptureDemoAsync(window, "restore-confirm-ru");
        vm.BackCommand.Execute(null);
        Assert.True(vm.CanSwitchAccount);

        window.Width = 940;
        window.Height = 780;
        Choose(RestoreFilter.All);
        list.SearchText = "Авито";
        await Until(() => list.Visible.Any(item => item.HasIcon));
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        await CaptureDemoAsync(window, "restore-ru-light");
        Application.Current.RequestedThemeVariant = ThemeVariant.Dark;
        await CaptureDemoAsync(window, "restore-ru-dark");
        Loc.ApplyLanguage("en-US");
        vm.RefreshLocalization();
        Choose(RestoreFilter.Purchases);
        Assert.Contains("Purchases", list.PurchasesText);
        AssertVisibleTextWithinWindow(window);
        await CaptureDemoAsync(window, "restore-en-dark");
        Application.Current.RequestedThemeVariant = ThemeVariant.Light;
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreviewUserJourney(bool dark)
    {
        if (Environment.GetEnvironmentVariable("PERENOS_UI_CAPTURES") is null) return;
        var window = Track(CreateWindow("ru-RU", 820));
        window.Height = 730;
        var vm = window.ViewModel;
        var previousTheme = Application.Current!.RequestedThemeVariant;
        Application.Current.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        async Task Shot(string name)
        {
            window.UpdateLayout();
            await CaptureDemoAsync(window, (dark ? "dark-" : "light-") + name);
        }
        try
        {
            await vm.Account.RefreshAsync();
            await SignInToDemoAsync(vm.Account);
            await Until(() => vm.Devices.Devices.Any(d => d.IsReady));
            vm.Services.Watcher.Dispose();
            await Shot("home");
            vm.RestoreAppsCommand.Execute(null);
            await Until(() => vm.Source?.IsReady == true);
            var device = vm.Source!;
            device.Status = DeviceStatus.Locked;
            await Shot("device");
            device.Status = DeviceStatus.Ready;
            vm.ChooseDeviceCommand.Execute(device);
            var reading = vm.PrimaryCommand.ExecuteAsync(null);
            await Shot("loading");
            await reading;
            await Until(() => vm.Restore.ShowList && vm.Restore.Visible.First().HasIcon);
            var list = vm.Restore;
            var avito = list.Visible.First(a => a.App.AppStoreId == 417281773);
            var alfa = list.Visible.First(a => a.App.AppStoreId == 353127685);
            await Until(() => avito.HasIcon && alfa.HasIcon);
            await Shot("apps");
            avito.IsSelected = true;
            list.SetFilterCommand.Execute(RestoreFilter.Purchases);
            list.SearchText = "альфа банк";
            await Shot("search");
            list.SetFilterCommand.Execute(RestoreFilter.All);
            list.SearchText = "вк";
            await Shot("vk");
            Assert.Equal(564177498, list.Visible[0].App.AppStoreId);
            Assert.Equal(6812868768, list.Visible[1].App.AppStoreId);
            list.ToggleServiceCommand.Execute(null);
            Assert.Equal(2, list.VisibleCount);
            Assert.True(avito.IsSelected);
            await Shot("only-vk");
            list.SearchText = "сбол";
            Assert.False(list.OnlyService);
            Assert.Contains(list.Visible, row => row.App.AppStoreId == 492224193);
            Assert.Contains(list.Visible, row => row.App.AppStoreId == 1631810724);
            Assert.Contains(list.Visible, row => row.App.AppStoreId == 6446776885);
            await Shot("sbol");
            list.SearchText = "сбер";
            await Shot("sber");
            list.ToggleServiceCommand.Execute(null);
            Assert.All(list.Visible, row => Assert.Equal("СберБанк Онлайн", row.Restore?.ServiceFamily));
            Assert.Contains(list.Visible, row => row.App.AppStoreId == 6499320220);
            Assert.Contains(list.Visible, row => row.App.AppStoreId == 6636482626);
            await Shot("only-sber");
            list.SearchText = "альфа банк";
            await Shot("alfa");
            list.SetFilterCommand.Execute(RestoreFilter.Catalog);
            list.SearchText = "417281773";
            await Shot("empty");
            list.SearchText = "";
            alfa.IsSelected = true;
            list.SetFilterCommand.Execute(RestoreFilter.Selected);
            await Shot("selected");
            await vm.PrimaryCommand.ExecuteAsync(null);
            await Shot("review");
            Assert.True(vm.IsInstallStep);
            Assert.True(vm.Install.IsReady);
            vm.ReturnToStepCommand.Execute(WizardStep.Apps);
            Assert.True(vm.IsAppsStep);
            Assert.Equal(2, list.SelectedCount);
            Assert.Empty(vm.ReviewApps);
        }
        finally
        {
            Application.Current!.RequestedThemeVariant = previousTheme;
            window.Close();
        }
    }

    private static async Task CaptureDemoAsync(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("PERENOS_UI_CAPTURES") is not { Length: > 0 } directory)
            return;
        Directory.CreateDirectory(directory);
        window.UpdateLayout();
        await Task.Delay(350); // Allow the theme and navigation transitions to settle in screenshots.
        Dispatcher.UIThread.RunJobs();
        using var bitmap = window.CaptureRenderedFrame();
        Assert.NotNull(bitmap);
        bitmap.Save(Path.Combine(directory, name + ".png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
    }

    private MainWindow Track(MainWindow window)
    {
        _windows.Add(window);
        return window;
    }

    private static MainWindow CreateWindow(string language, double? width = null)
    {
        if (App.Instance?.MainWindow is { } existing)
        {
            existing.ViewModel.Services.Settings.Current.Language = language;
            Loc.ApplyLanguage(language);
            if (width.HasValue)
                existing.Width = width.Value;
            existing.Show();
            return existing;
        }

        Environment.SetEnvironmentVariable("PERENOS_DEMO", "1");
        Environment.SetEnvironmentVariable("PERENOS_LANGUAGE", language);
        var services = AppServices.Create();
        Loc.ApplyLanguage(language);
        var window = new MainWindow(services);
        if (width.HasValue)
            window.Width = width.Value;
        services.Watcher.Start();
        window.Show();
        return window;
    }

    public void Dispose()
    {
        foreach (var window in _windows)
        {
            window.Close();
            window.ViewModel.Services.Dispose();
            var directory = window.ViewModel.Services.Paths.DataDirectory;
            if (Directory.Exists(directory) && Path.GetFileName(directory).StartsWith("PerenosDemo-", StringComparison.Ordinal))
                Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task Until(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (condition())
            {
                Dispatcher.UIThread.RunJobs();
                return;
            }
            await Task.Delay(100);
            Dispatcher.UIThread.RunJobs();
        }
        throw new TimeoutException("The UI did not reach the expected state.");
    }

    private static async Task SignInToDemoAsync(AccountViewModel account, string email = "demo@example.com")
    {
        account.InputEmail = email;
        account.InputPassword = "demo-password";
        await account.SignInCommand.ExecuteAsync(null);
        account.InputCode = "123456";
        await account.SignInCommand.ExecuteAsync(null);
        Assert.True(account.IsSignedIn);
    }
}
