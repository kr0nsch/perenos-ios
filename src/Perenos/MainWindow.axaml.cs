using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Perenos.Services;
using Perenos.ViewModels;
using Perenos.Views;

namespace Perenos;

public sealed partial class MainWindow : Window
{
    private bool _closeConfirmed;
    private bool _confirmingClose;
    private Avalonia.Threading.DispatcherTimer? _stepTimer;
    private Avalonia.Controls.Control? _stepView;
    private readonly System.Diagnostics.Stopwatch _stepClock = new();

    public MainWindow() => InitializeComponent();

    public MainWindow(AppServices services)
    {
        ViewModel = new MainViewModel(services, new AvaloniaUiDispatcher())
        {
            FolderPicker = () => PickFolderAsync(this),
        };
        DataContext = ViewModel;
        InitializeComponent();
        AddHandler(KeyDownEvent, OnShortcut, RoutingStrategies.Tunnel);
        SizeChanged += (_, e) =>
        {
            Classes.Set("compact", e.NewSize.Height < 680 || e.NewSize.Width < 760);
            Classes.Set("wide", e.NewSize.Width >= 1080);
        };
        Closed += (_, _) => EndTransition();
        // Windows draws its own caption buttons in the title bar row; macOS and Linux keep the
        // native window title bar, so the custom brand and captions stay hidden there.
        if (!OperatingSystem.IsWindows())
        {
            ExtendClientAreaToDecorationsHint = false;
            BrandPanel.IsVisible = false;
            CaptionButtons.IsVisible = false;
        }
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty)
            {
                MaximizeGlyph.IsVisible = WindowState != WindowState.Maximized;
                RestoreGlyph.IsVisible = WindowState == WindowState.Maximized;
                UpdateSizeLabel();
            }
        };
        ViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.Step))
                AnimateCurrentStep();
            if (e.PropertyName == nameof(MainViewModel.ReduceMotion) && ViewModel.ReduceMotion)
                EndTransition();
            if (string.IsNullOrEmpty(e.PropertyName))
                UpdateSizeLabel();
        };
        Closing += OnClosing;
    }

    public MainViewModel ViewModel { get; } = null!;

    private void UpdateSizeLabel() => AutomationProperties.SetName(SizeButton,
        Loc.Get(WindowState == WindowState.Maximized ? "Window_Restore" : "Window_Maximize"));

    // Keep shortcuts reachable from the footer. Do not steal input from a text field or popup.
    private void OnShortcut(object? sender, KeyEventArgs e)
    {
        if (e.Handled || !ViewModel.CanNavigate) return;
        var commandKey = e.KeyModifiers == KeyModifiers.Control ||
            OperatingSystem.IsMacOS() && e.KeyModifiers == KeyModifiers.Meta;
        if (commandKey && (e.Key == Key.OemComma || e.PhysicalKey == PhysicalKey.Comma) && !ViewModel.Account.IsBusy)
        {
            e.Handled = true;
            ShowSettings(this, e);
            return;
        }
        if (e.Key == Key.Left && e.KeyModifiers == KeyModifiers.Alt &&
            ViewModel.ShowBack && !ViewModel.Account.IsBusy)
        {
            e.Handled = true;
            ViewModel.BackCommand.Execute(null);
            return;
        }

        if (!ViewModel.IsAppsStep || ViewModel.ShowRestoreSignIn || ViewModel.AppList.IsLoading)
            return;

        if (commandKey && (e.Key == Key.F || e.PhysicalKey == PhysicalKey.F))
            e.Handled = AppsStep.FocusSearch();
        else if ((e.Key == Key.F5 && e.KeyModifiers == KeyModifiers.None ||
                  commandKey && (e.Key == Key.R || e.PhysicalKey == PhysicalKey.R))
                 && ViewModel.RetryAppsCommand.CanExecute(null))
        {
            ViewModel.RetryAppsCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void AnimateCurrentStep()
    {
        EndTransition();
        if (ViewModel.ReduceMotion) return;
        var view = new Control[] { StartStep, LaterStep, DeviceStep, AppsStep, InstallStep }
            .FirstOrDefault(step => step.IsVisible);
        if (view is null)
            return;
        _stepView = view;
        var transform = new Avalonia.Media.TranslateTransform();
        view.RenderTransform = transform;
        view.Opacity = 0.6;
        _stepClock.Restart();
        _stepTimer ??= new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _stepTimer.Tick -= OnStepTick;
        _stepTimer.Tick += OnStepTick;
        _stepTimer.Start();
    }

    private void OnStepTick(object? sender, EventArgs e)
    {
        if (_stepView is null)
            return;
        var t = Math.Min(1, _stepClock.Elapsed.TotalMilliseconds / 165);
        var eased = 1 - Math.Pow(1 - t, 3);
        _stepView.Opacity = 0.6 + 0.4 * eased;
        if (_stepView.RenderTransform is Avalonia.Media.TranslateTransform transform)
            transform.Y = 6 * (1 - eased);
        if (t >= 1)
            EndTransition();
    }

    private void EndTransition()
    {
        _stepTimer?.Stop();
        _stepClock.Stop();
        if (_stepView is null) return;
        _stepView.Opacity = 1;
        _stepView.RenderTransform = null;
        _stepView = null;
    }

    private void TitleBarPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || IsInteractiveSource(e.Source))
            return;
        BeginMoveDrag(e);
    }

    private void TitleBarDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (IsInteractiveSource(e.Source))
            return;
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private static bool IsInteractiveSource(object? source) =>
        source is Avalonia.Interactivity.Interactive interactive &&
        interactive.FindAncestorOfType<Button>(includeSelf: true) is not null;

    private void MinimizeWindow(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void ToggleMaximize(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseWindow(object? sender, RoutedEventArgs e) => Close();

    private async void ShowSettings(object? sender, RoutedEventArgs e)
    {
        if (!ViewModel.CanNavigate)
            return;
        var settings = new SettingsWindow(ViewModel);
        var previousPicker = ViewModel.FolderPicker;
        ViewModel.FolderPicker = () => PickFolderAsync(settings);
        try
        {
            await ViewModel.RunDialogAsync(() => settings.ShowDialog(this));
        }
        finally
        {
            ViewModel.FolderPicker = previousPicker;
        }
        await ViewModel.Library.RefreshAsync();
    }

    private static async Task<string?> PickFolderAsync(TopLevel owner)
    {
        if (!owner.StorageProvider.CanOpen)
            throw new NotSupportedException();
        var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            AllowMultiple = false,
            Title = Loc.Get("Settings_Folder"),
        });
        if (folders.Count == 0)
            return null;
        using var folder = folders[0];
        return folder.TryGetLocalPath() ?? throw new NotSupportedException();
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeConfirmed || !ViewModel.Install.IsRunning)
            return;
        e.Cancel = true;
        if (_confirmingClose) return;
        _confirmingClose = true;
        try
        {
            if (!await MessageWindow.ConfirmAsync(this, ViewModel.Install.Flow == Flow.Save))
                return;
        }
        finally
        {
            _confirmingClose = false;
        }
        _closeConfirmed = true;
        ViewModel.Install.Cancel();
        for (var i = 0; i < 50 && ViewModel.Install.IsRunning; i++)
            await Task.Delay(100);
        Close();
    }
}
