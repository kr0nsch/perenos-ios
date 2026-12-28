using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Perenos.ViewModels;

namespace Perenos.Views;

public sealed partial class SignInWindow : Window
{
    public SignInWindow() => InitializeComponent();

    public SignInWindow(AccountViewModel account)
    {
        DataContext = account;
        InitializeComponent();
        account.PropertyChanged += OnAccountChanged;
        Closed += (_, _) =>
        {
            account.PropertyChanged -= OnAccountChanged;
            account.DismissSignIn();
        };
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void OnAccountChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AccountViewModel.State) && DataContext is AccountViewModel { IsSignedIn: true })
            Close();
    }
}
