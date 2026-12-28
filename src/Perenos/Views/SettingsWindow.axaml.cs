using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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
        AddHandler(KeyDownEvent, NavigateSections, RoutingStrategies.Tunnel);
        Closed += (_, _) => _viewModel.CheckForUpdatesCommand.Cancel();
        LoadPreferences();
        AccountBox.ItemsSource = viewModel.Account.KnownAccounts;
        AccountBox.SelectedItem = viewModel.Services.Settings.Current.KnownAccounts
            .FirstOrDefault(a => string.Equals(a, viewModel.Services.Settings.Current.ActiveAccount, StringComparison.OrdinalIgnoreCase));
        _loading = false;
    }

    private void LoadPreferences()
    {
        var current = _viewModel.Services.Settings.Current;
        LanguageBox.ItemsSource = new[] { Loc.Get("Settings_LanguageSystem"), "English", "Русский" };
        LanguageBox.SelectedIndex = current.Language switch { "en-US" => 1, "ru-RU" => 2, _ => 0 };
        ThemeBox.ItemsSource = new[] { Loc.Get("Settings_ThemeSystem"), Loc.Get("Settings_ThemeLight"), Loc.Get("Settings_ThemeDark") };
        ThemeBox.SelectedIndex = (int)current.Theme;
    }

    private void NavigateSections(object? sender, KeyEventArgs e)
    {
        if (e.Handled || LanguageBox.IsDropDownOpen || ThemeBox.IsDropDownOpen || AccountBox.IsDropDownOpen)
            return;

        int next;
        var count = Sections.ItemCount;
        if (e.Key == Key.Tab && e.KeyModifiers is KeyModifiers.Control or (KeyModifiers.Control | KeyModifiers.Shift))
            next = (Sections.SelectedIndex + (e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1) + count) % count;
        else if (e.Source is TabItem && e.KeyModifiers == KeyModifiers.None)
            next = e.Key switch
            {
                Key.Left => (Sections.SelectedIndex + count - 1) % count,
                Key.Right => (Sections.SelectedIndex + 1) % count,
                Key.Home => 0,
                Key.End => count - 1,
                _ => -1,
            };
        else return;

        if (next < 0 || Sections.Items[next] is not TabItem tab) return;
        e.Handled = true;
        Sections.SelectedIndex = next;
        tab.Focus(NavigationMethod.Directional);
    }

    private void LanguageChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading || LanguageBox.SelectedIndex < 0)
            return;
        var language = LanguageBox.SelectedIndex switch { 1 => "en-US", 2 => "ru-RU", _ => "" };
        _viewModel.Services.Settings.Current.Language = language;
        _viewModel.Services.Settings.Save();
        Loc.ApplyLanguage(language);
        _viewModel.RefreshLocalization();
        _loading = true;
        try
        {
            LoadPreferences();
        }
        finally
        {
            _loading = false;
        }
    }

    private void ThemeChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading || ThemeBox.SelectedIndex < 0)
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

    private void OpenGitHub(object? sender, RoutedEventArgs e) => Shell.Open(AppServices.RepositoryUrl);

    private void OpenLicenses(object? sender, RoutedEventArgs e)
    {
        var path = Path.Combine(_viewModel.Services.Paths.AppDirectory, "THIRD-PARTY-NOTICES.txt");
        Shell.Open(File.Exists(path) ? path : $"{AppServices.RepositoryUrl}/blob/main/THIRD-PARTY-NOTICES.txt");
    }

    private void OpenLogs(object? sender, RoutedEventArgs e) => Shell.Open(_viewModel.Services.Paths.LogsDirectory);

    private void CloseWindow(object? sender, RoutedEventArgs e) => Close();
}
