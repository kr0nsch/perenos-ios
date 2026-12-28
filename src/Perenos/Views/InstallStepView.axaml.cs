using Avalonia.Controls;

namespace Perenos.Views;

public sealed partial class InstallStepView : UserControl
{
    public InstallStepView()
    {
        InitializeComponent();
        // A popup lives outside its owner's visual tree. Dismiss it on sign-out,
        // navigation and run start even when the owner itself just became hidden.
        ReviewAppsButton.PropertyChanged += (_, change) =>
        {
            if (change.Property == IsEnabledProperty && !ReviewAppsButton.IsEnabled)
                ReviewAppsButton.Flyout?.Hide();
        };
    }
}
