using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perenos.Core.Devices;
using Perenos.Services;

namespace Perenos.ViewModels;

public enum DeviceStatus
{
    Connecting,
    WaitingForTrust,
    Locked,
    TrustDenied,
    Ready,
    Error,
}

public sealed partial class DeviceItemViewModel : ObservableObject
{
    private readonly Func<DeviceItemViewModel, Task> _prepare;

    public DeviceItemViewModel(string udid, Func<DeviceItemViewModel, Task> prepare)
    {
        Udid = udid;
        _prepare = prepare;
    }

    public string Udid { get; }

    internal CancellationTokenSource Lifetime { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InlineName))]
    public partial string Name { get; set; } = "iPhone";

    /// <summary>Inline instructions need room for the rest of the sentence, even with a long device name.</summary>
    public string InlineName
    {
        get
        {
            var name = Name.ReplaceLineEndings(" ");
            if (name.Length <= 26)
                return name;
            var elements = System.Globalization.StringInfo.ParseCombiningCharacters(name);
            return elements.Length <= 26 ? name : $"{name[..elements[18]]}…{name[elements[^7]..]}";
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subtitle))]
    public partial string Model { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subtitle))]
    public partial string OsVersion { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subtitle))]
    public partial long? FreeBytes { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(IsBusy), nameof(IsReady), nameof(CanRetry), nameof(NeedsAttention), nameof(IsSelectable), nameof(IsConnecting), nameof(ShowUnselected), nameof(AccessibleStatus))]
    public partial DeviceStatus Status { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    public partial string? ErrorText { get; set; }

    /// <summary>Shows the blue checkmark for the device chosen in this step.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleStatus), nameof(ShowUnselected))]
    public partial bool IsChosen { get; set; }

    [ObservableProperty]
    public partial bool ShowSeparator { get; set; }

    /// <summary>In the target step, the source iPhone is listed but cannot be picked.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSelectable), nameof(RoleText), nameof(HasRole), nameof(ShowUnselected), nameof(AccessibleStatus))]
    public partial bool IsSourceDevice { get; set; }

    public string Subtitle
    {
        get
        {
            List<string> parts = [];
            if (!string.IsNullOrEmpty(Model))
                parts.Add(Model);
            if (!string.IsNullOrEmpty(OsVersion))
                parts.Add(Loc.Format("Device_IosVersion", OsVersion));
            if (FreeBytes is { } free)
                parts.Add(Loc.Format("Device_FreeSpace", Format.Bytes(free)));
            return string.Join("  ·  ", parts);
        }
    }

    public string StatusText => Status switch
    {
        DeviceStatus.Connecting => Loc.Get("Device_Status_Connecting"),
        DeviceStatus.WaitingForTrust => Loc.Get("Device_Status_TapTrust"),
        DeviceStatus.Locked => Loc.Get("Device_Status_Unlock"),
        DeviceStatus.TrustDenied => Loc.Get("Device_TrustDeniedHint"),
        DeviceStatus.Error => ErrorText ?? Loc.Get("Device_Status_Error"),
        _ => "",
    };

    public bool IsBusy => Status is DeviceStatus.Connecting or DeviceStatus.WaitingForTrust or DeviceStatus.Locked;

    public bool IsReady => Status == DeviceStatus.Ready;

    public bool CanRetry => Status is DeviceStatus.TrustDenied or DeviceStatus.Error;

    public bool NeedsAttention => !IsReady && !IsConnecting;

    public bool ShowUnselected => IsSelectable && !IsChosen;

    public bool IsConnecting => Status == DeviceStatus.Connecting;

    public string AccessibleStatus => IsChosen ? Loc.Get("Device_Chosen") : HasRole ? RoleText : StatusText;

    public bool IsSelectable => IsReady && !IsSourceDevice;

    public bool HasRole => IsSourceDevice;

    public string RoleText => IsSourceDevice ? Loc.Get("Device_Role_Source") : "";

    [RelayCommand]
    private Task RetryAsync() => _prepare(this);

    public void RefreshLocalization() => OnPropertyChanged((string?)null);

    public override string ToString() => string.IsNullOrEmpty(StatusText) ? $"{Name}, {Subtitle}" : $"{Name}, {StatusText}";

    internal void Apply(DeviceInfo info)
    {
        Name = info.Name;
        Model = info.ModelName;
        OsVersion = info.OsVersion;
        FreeBytes = info.FreeBytes;
    }
}
