using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using Perenos.Core;
using Perenos.Services;
using Perenos.ViewModels;

namespace Perenos.Views;

public sealed partial class SettingsWindow : Window
{
    private readonly MainViewModel _viewModel = null!;
    private bool _loading = true;

    public SettingsWindow() => InitializeComponent();

    public SettingsWindow(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        LanguageBox.ItemsSource = new[] { Loc.Get("Settings_LanguageSystem"), "English", "Русский" };
        LanguageBox.SelectedIndex = viewModel.Services.Settings.Current.Language switch { "en-US" => 1, "ru-RU" => 2, _ => 0 };
        ThemeBox.ItemsSource = new[] { Loc.Get("Settings_ThemeSystem"), Loc.Get("Settings_ThemeLight"), Loc.Get("Settings_ThemeDark") };
        ThemeBox.SelectedIndex = (int)viewModel.Services.Settings.Current.Theme;
        AccountBox.ItemsSource = viewModel.Account.KnownAccounts;
        AccountBox.SelectedItem = viewModel.Services.Settings.Current.KnownAccounts
            .FirstOrDefault(a => string.Equals(a, viewModel.Services.Settings.Current.ActiveAccount, StringComparison.OrdinalIgnoreCase));
        _loading = false;
        if (!OperatingSystem.IsWindows())
        {
            ExtendClientAreaToDecorationsHint = false;
            DialogTitleBar.IsVisible = false;
        }
    }

    private void DragTitleBar(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        if (e.Source is Avalonia.Interactivity.Interactive interactive &&
            interactive.FindAncestorOfType<Button>(includeSelf: true) is not null)
            return;
        BeginMoveDrag(e);
    }

    private void LanguageChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading)
            return;
        var language = LanguageBox.SelectedIndex switch { 1 => "en-US", 2 => "ru-RU", _ => "" };
        _viewModel.Services.Settings.Current.Language = language;
        _viewModel.Services.Settings.Save();
        Loc.ApplyLanguage(language);
        _viewModel.RefreshLocalization();
        Close();
        App.Instance?.BringToFront();
    }

    private void ThemeChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading)
            return;
        var theme = (ThemePreference)ThemeBox.SelectedIndex;
        _viewModel.Services.Settings.Current.Theme = theme;
        _viewModel.Services.Settings.Save();
        App.Instance?.ApplyTheme(theme);
    }

    private async void AccountChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading || !_viewModel.CanSwitchAccount || AccountBox.SelectedItem is not string email ||
            (_viewModel.Account.IsSignedIn && email.Equals(_viewModel.Account.Email, StringComparison.OrdinalIgnoreCase)))
            return;
        await _viewModel.Account.SwitchAccountCommand.ExecuteAsync(email);
        _loading = true;
        AccountBox.SelectedItem = _viewModel.Account.KnownAccounts
            .FirstOrDefault(a => email.Equals(a, StringComparison.OrdinalIgnoreCase));
        _loading = false;
    }

    private void OpenFolder(object? sender, RoutedEventArgs e) => Shell.Open(_viewModel.Services.DownloadDirectory);

    private void OpenGitHub(object? sender, RoutedEventArgs e) => Shell.Open(AppServices.RepositoryUrl);

    private void OpenLicenses(object? sender, RoutedEventArgs e)
    {
        var path = Path.Combine(_viewModel.Services.Paths.AppDirectory, "THIRD-PARTY-NOTICES.txt");
        Shell.Open(File.Exists(path) ? path : $"{AppServices.RepositoryUrl}/blob/main/THIRD-PARTY-NOTICES.txt");
    }

    private void OpenLogs(object? sender, RoutedEventArgs e) => Shell.Open(_viewModel.Services.Paths.LogsDirectory);

    private string? _updateUrl;

    private async void CheckUpdates(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button || !button.IsEnabled)
            return;
        button.IsEnabled = false;
        _viewModel.UpdateStatusText = Loc.Get("Settings_Checking");
        UpdateLink.IsVisible = false;
        try
        {
            // Perenos needs its pinned engine patches. Only a complete app package is compatible.
            var app = await _viewModel.Updates.CheckAppAsync(_viewModel.Services.AppVersion);
            if (app is null)
            {
                _viewModel.UpdateStatusText = Loc.Get("Settings_UpToDate");
                _updateUrl = null;
                return;
            }

            _viewModel.UpdateStatusText = Loc.Format("Settings_UpdateAvailable", app.Component, app.Latest);
            _updateUrl = app.Url;
            UpdateLink.IsVisible = true;
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Update check failed: {ex.Message}");
            _viewModel.UpdateStatusText = Loc.Get("Settings_UpdateFailed");
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private void OpenUpdate(object? sender, RoutedEventArgs e)
    {
        if (_updateUrl is not null)
            Shell.Open(_updateUrl);
    }

    private void CloseWindow(object? sender, RoutedEventArgs e) => Close();
}
