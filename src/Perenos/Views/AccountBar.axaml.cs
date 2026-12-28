using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Perenos.ViewModels;

namespace Perenos.Views;

public sealed partial class AccountBar : UserControl
{
    public AccountBar() => AvaloniaXamlLoader.Load(this);

    private async void ShowSignIn(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel viewModel && viewModel.Account.IsSignedOut && !viewModel.Account.IsBusy && TopLevel.GetTopLevel(this) is Window owner)
            await viewModel.RunDialogAsync(() => new SignInWindow(viewModel.Account).ShowDialog(owner));
    }
}
