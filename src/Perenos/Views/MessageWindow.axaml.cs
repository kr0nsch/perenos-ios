using Avalonia.Controls;
using Avalonia.Interactivity;
using Perenos.Services;

namespace Perenos.Views;

public sealed partial class MessageWindow : Window
{
    public MessageWindow() => InitializeComponent();

    public MessageWindow(string title, string body, string confirm, string cancel)
    {
        InitializeComponent();
        Title = title;
        Heading.Text = title;
        Body.Text = body;
        ConfirmButton.Content = confirm;
        ContinueButton.Content = cancel;
        Opened += (_, _) => ContinueButton.Focus();
    }

    public static Task<bool> ConfirmAsync(Window owner, bool saving) =>
        new MessageWindow(Loc.Get(saving ? "Close_SaveTitle" : "Close_Title"), Loc.Get(saving ? "Close_SaveBody" : "Close_Body"),
            Loc.Get("Close_Quit"), Loc.Get(saving ? "Close_SaveContinue" : "Close_Continue"))
            .ShowDialog<bool>(owner);

    private void Confirm(object? sender, RoutedEventArgs e) => Close(true);

    private void Cancel(object? sender, RoutedEventArgs e) => Close(false);
}
