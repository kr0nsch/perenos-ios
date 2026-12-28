using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Perenos.Services;

namespace Perenos.Views;

public sealed partial class DeviceStepView : UserControl
{
    private readonly DispatcherTimer _pulse = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch _clock = new();
    private bool _attached;

    public DeviceStepView()
    {
        InitializeComponent();
        _pulse.Tick += (_, _) => Pulse();
        Discovery.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty)
                UpdateDiscovery();
        };
        AttachedToVisualTree += (_, _) => { _attached = true; UpdateDiscovery(); };
        DetachedFromVisualTree += (_, _) => { _attached = false; UpdateDiscovery(); };
    }

    private void UpdateDiscovery()
    {
        if (_attached && Discovery.IsVisible)
        {
            _clock.Restart();
            _pulse.Start();
        }
        else
        {
            _pulse.Stop();
            _clock.Stop();
        }
    }

    private void GetAppleDevices(object? sender, RoutedEventArgs e) =>
        Shell.Open("ms-windows-store://pdp/?ProductId=9NP83LWLPZ9K");

    private void Pulse()
    {
        if (!IsEffectivelyVisible)
            return;
        var seconds = _clock.Elapsed.TotalSeconds;
        Animate(PulseA, seconds % 2.2);
        Animate(PulseB, (seconds + 1.1) % 2.2);
    }

    private static void Animate(Ellipse ring, double phase)
    {
        var fraction = phase / 2.2;
        var eased = 1 - (1 - fraction) * (1 - fraction);
        var scale = 0.60 + 0.40 * eased;
        if (ring.RenderTransform is ScaleTransform transform)
        {
            transform.ScaleX = scale;
            transform.ScaleY = scale;
        }
        ring.Opacity = 0.45 * (1 - eased);
    }
}
