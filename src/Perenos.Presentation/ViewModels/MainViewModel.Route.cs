using CommunityToolkit.Mvvm.Input;
using Perenos.Services;

namespace Perenos.ViewModels;

public sealed record RouteStop(WizardStep Destination, int Number, string Label, bool IsCurrent,
    bool Passed, bool CanReturn, bool HasNext)
{
    public bool IsFuture => !IsCurrent && !Passed;
}

public sealed partial class MainViewModel
{
    private IReadOnlyList<RouteStop> _route = [];
    public IReadOnlyList<RouteStop> Route => _route;

    public bool HasReadyDevice => Devices.IsServiceAvailable && Devices.Devices.Any(d => d.IsReady);
    public string ConnectionText
    {
        get
        {
            if (Devices.IsServiceMissing) return ServiceTitle;
            var ready = Devices.Devices.Where(d => d.IsReady).ToList();
            return ready.Count switch
            {
                > 1 => Loc.Format("Ux_ReadyCount", ready.Count),
                1 => Loc.Format("Ux_Connected", ready[0].Name),
                _ => Devices.Devices.FirstOrDefault()?.StatusText ?? Loc.Get("Ux_Waiting"),
            };
        }
    }

    private void RefreshRoute()
    {
        if (IsStartStep)
        {
            OnPropertyChanged(nameof(HasReadyDevice));
            OnPropertyChanged(nameof(ConnectionText));
        }

        // Rebuild only when the path, navigation state or language changes.
        // List updates must not steal focus from the previous-step buttons.
        var steps = FlowSteps;
        var current = StepIndex;
        var canReturn = ShowBack && !Account.IsBusy && !Install.IsRunning;
        var next = !ShowStepProgress ? Array.Empty<RouteStop>() : steps.Select((dest, i) =>
        {
            string label = dest switch
            {
                _ when i == current && ShowSignInPanel => Loc.Get("Route_SignIn"),
                WizardStep.Source => Loc.Get(Flow == Flow.Now || Flow == Flow.Save && _restoreAppsToSave is null ? "Step_OldIPhone" : "Step_YourIPhone"),
                WizardStep.Target => Loc.Get(Flow == Flow.Now ? "Step_NewIPhone" : "Step_YourIPhone"),
                WizardStep.Apps => Loc.Get("Step_Apps"),
                _ when Install.IsFinished => Loc.Get("Step_Results"),
                _ when Install.IsRunning => Loc.Get(Flow == Flow.Save ? "Step_Save" : "Step_Install"),
                _ => Loc.Get("Ux_Check"),
            };
            return new RouteStop(dest, i + 1, label, i == current, i < current, canReturn && i < current, i + 1 < steps.Length);
        }).ToArray();
        if (_route.SequenceEqual(next))
            return;
        _route = next;
        OnPropertyChanged(nameof(Route));
    }

    [RelayCommand]
    private void ReturnToStep(WizardStep destination)
    {
        if (!ShowStepProgress || !ShowBack || Account.IsBusy || Install.IsRunning) return;
        var index = Array.IndexOf(FlowSteps, destination);
        if (index < 0 || index >= StepIndex) return;
        // Reuse ordinary Back so leaving a review also clears its pending operation.
        for (var n = StepIndex - index; n > 0 && ShowBack && Step != destination; n--)
            Back();
    }
}
