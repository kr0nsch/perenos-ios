using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Perenos.ViewModels;

namespace Perenos.Views;

public sealed partial class SignInPanel : UserControl
{
    private AccountViewModel? _account;

    public SignInPanel()
    {
        InitializeComponent();
        Loaded += (_, _) => ObserveAccount();
        Unloaded += (_, _) => ObserveAccount();
        DataContextChanged += (_, _) => ObserveAccount();
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && IsVisible) QueueFocus();
        };
    }

    private void ObserveAccount()
    {
        // The wizard keeps hidden steps alive. Only the visible form may move keyboard focus.
        var next = IsLoaded ? DataContext as AccountViewModel : null;
        if (_account == next) return;
        if (_account is not null) _account.PropertyChanged -= OnAccountChanged;
        _account = next;
        if (_account is null) return;
        _account.PropertyChanged += OnAccountChanged;
        QueueFocus();
    }

    private void OnAccountChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AccountViewModel.IsCodeRequired) or nameof(AccountViewModel.IsBusy))
            QueueFocus();
    }

    private void QueueFocus()
    {
        if (!IsVisible || _account is null) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (_account is not { IsSignedOut: true, IsIdle: true } account || !IsEffectivelyVisible) return;
            if (account.IsCodeRequired)
            {
                CodeField.Focus();
                CodeField.SelectAll();
            }
            else if (EmailField.IsFocused || string.IsNullOrWhiteSpace(account.InputEmail))
                EmailField.Focus();
            else
                PasswordField.Focus();
        }, DispatcherPriority.Loaded);
    }

    private async void SubmitOnEnter(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not AccountViewModel { IsIdle: true } account) return;
        e.Handled = true;
        if (account.SignInCommand.CanExecute(null))
            await account.SignInCommand.ExecuteAsync(null);
        else if (string.IsNullOrWhiteSpace(account.InputEmail))
            EmailField.Focus();
        else if (account.InputPassword.Length == 0)
            PasswordField.Focus();
        else if (account.IsCodeRequired)
            CodeField.Focus();
    }
}
