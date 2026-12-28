using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Perenos.Views;

/// <summary>Shared Windows title bar. Other platforms use the native window frame.</summary>
public sealed partial class DialogHeader : UserControl
{
    public static readonly StyledProperty<string?> CaptionProperty =
        AvaloniaProperty.Register<DialogHeader, string?>(nameof(Caption));

    public string? Caption
    {
        get => GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    public DialogHeader() => InitializeComponent();

    private void DragTitleBar(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ||
            e.Source is Visual visual && visual.FindAncestorOfType<Button>(includeSelf: true) is not null)
            return;
        (TopLevel.GetTopLevel(this) as Window)?.BeginMoveDrag(e);
    }

    private void CloseWindow(object? sender, RoutedEventArgs e) => (TopLevel.GetTopLevel(this) as Window)?.Close();
}
