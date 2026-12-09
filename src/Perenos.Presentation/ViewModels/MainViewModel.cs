using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perenos.Core;
using Perenos.Core.Devices;
using Perenos.Core.Library;
using Perenos.Core.Transfer;
using Perenos.Services;

namespace Perenos.ViewModels;

public enum WizardStep
{
    /// <summary>Choose a task.</summary>
    Start,

    /// <summary>The library: add apps from an iPhone or install saved apps.</summary>
    Later,
    Source,
    Apps,
    Target,
    Install,
}

/// <summary>What the steps after the start screen are doing.</summary>
public enum Flow
{
    /// <summary>Both iPhones connected: download each app and install it right away.</summary>
    Now,

    /// <summary>Old iPhone only: save its apps on this PC.</summary>
    Save,

    /// <summary>New iPhone only: install apps saved on this PC.</summary>
    InstallSaved,

    /// <summary>One iPhone: update or reinstall apps owned by the account.</summary>
    Restore,
}

/// <summary>
/// The whole app: the start screen, then one of four short flows built from the same steps.
/// Owns the shared footer (Back / primary button) so every step behaves the same way.
/// </summary>
public enum NavigationSection
{
    None,
    Now,
    Restore,
    Library,
}

public sealed partial class MainViewModel : ObservableObject
{
    private static readonly WizardStep[] NowSteps = [WizardStep.Source, WizardStep.Apps, WizardStep.Target, WizardStep.Install];
    private static readonly WizardStep[] SaveSteps = [WizardStep.Source, WizardStep.Apps, WizardStep.Install];
    private static readonly WizardStep[] InstallSavedSteps = [WizardStep.Target, WizardStep.Apps, WizardStep.Install];
    private static readonly WizardStep[] RestoreSteps = [WizardStep.Source, WizardStep.Apps, WizardStep.Install];
    private static readonly WizardStep[] ResumeSteps = [WizardStep.Install];
    private IReadOnlyList<PendingDownload>? _resumeDownloads;
    private IReadOnlyList<InstalledApp>? _restoreAppsToSave;

    public MainViewModel(AppServices services, IUiDispatcher dispatcher)
    {
        Services = services;
        Icons = new IconCache(services.IconsDirectory);
        Devices = new DeviceListViewModel(services.Watcher, services.Devices, dispatcher);
        Apps = new AppsViewModel(services.Devices, services.StorefrontScanner, Icons, dispatcher);
        Restore = new RestoreAppsViewModel(services.Devices, services.RestorableAppScanner, Icons, dispatcher);
        Saved = new SavedAppsViewModel(services.Devices, Icons);
        Library = new LibraryViewModel(services);
        Account = new AccountViewModel(services.AppStore, services);
        Install = new InstallViewModel(services, Icons, dispatcher);

        Devices.StateChanged += (_, _) => OnDevicesChanged();
        Apps.PropertyChanged += OnChildChanged;
        Restore.PropertyChanged += OnChildChanged;
        Saved.PropertyChanged += OnChildChanged;
        Library.PropertyChanged += OnChildChanged;
        Account.PropertyChanged += OnChildChanged;
        Install.PropertyChanged += OnChildChanged;
        Install.Items.CollectionChanged += (_, _) => RefreshAll();
        AutoUpdate = new AutoUpdateService(
            new UpdateChecker(new HttpClient()),
            services.Paths,
            services.AppVersion,
            () => Install.IsRunning || Apps.IsLoading || Restore.IsLoading || Account.IsBusy,
            OperatingSystem.IsWindows()
                ? new WindowsUpdateApplier(services.Paths)
                : OperatingSystem.IsLinux()
                    ? new LinuxUpdateApplier(services.Paths)
                    : new MacUpdateApplier());
        if (!services.IsDemo)
            _ = RunUpdateLoopAsync(dispatcher);
        _ = Library.RefreshAsync();
        RefreshPending();
    }

    public AutoUpdateService AutoUpdate { get; }

    [ObservableProperty]
    public partial string UpdateStatusText { get; set; } = Loc.Get("Settings_CheckUpdatesHint");

    public bool AutoUpdateEnabled
    {
        get => Services.Settings.Current.AutoUpdate;
        set
        {
            if (Services.Settings.Current.AutoUpdate == value)
                return;
            Services.Settings.Current.AutoUpdate = value;
            Services.Settings.Save();
            OnPropertyChanged();
        }
    }

    private async Task RunUpdateLoopAsync(IUiDispatcher dispatcher)
    {
        await Task.Delay(TimeSpan.FromSeconds(20)).ConfigureAwait(false);
        while (true)
        {
            var nextCheck = TimeSpan.FromHours(6);
            if (AutoUpdateEnabled)
            {
                try
                {
                    var outcome = await AutoUpdate.RunOnceAsync().ConfigureAwait(false);
                    if (outcome == UpdateOutcome.Deferred)
                        nextCheck = TimeSpan.FromSeconds(30);
                    var key = outcome switch
                    {
                        UpdateOutcome.UpToDate or UpdateOutcome.NoAsset => "Settings_UpToDate",
                        UpdateOutcome.Deferred => "Update_Status_Deferred",
                        UpdateOutcome.RestartRequested => "Update_Status_Applying",
                        UpdateOutcome.FallbackOpened => "Update_Status_Fallback",
                        _ => "Settings_UpdateFailed",
                    };
                    dispatcher.TryEnqueue(() => UpdateStatusText = Loc.Get(key));
                    if (outcome == UpdateOutcome.RestartRequested)
                    {
                        Services.Settings.Save();
                        Environment.Exit(0);
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Warn($"Update check failed: {ex.Message}");
                    dispatcher.TryEnqueue(() => UpdateStatusText = Loc.Get("Settings_UpdateFailed"));
                }
            }
            await Task.Delay(nextCheck).ConfigureAwait(false);
        }
    }

    public AppServices Services { get; }

    public IconCache Icons { get; }

    public DeviceListViewModel Devices { get; }

    public AppsViewModel Apps { get; }

    public RestoreAppsViewModel Restore { get; }

    public SavedAppsViewModel Saved { get; }

    public LibraryViewModel Library { get; }

    public AccountViewModel Account { get; }

    public InstallViewModel Install { get; }

    public bool IsToolMissing => !Services.AppStore.IsAvailable;

    public bool CanNavigate => !Install.IsRunning;

    public NavigationSection NavigationSection => Step switch
    {
        WizardStep.Later => NavigationSection.Library,
        WizardStep.Start => NavigationSection.None,
        _ => Flow switch
        {
            Flow.Now => NavigationSection.Now,
            Flow.Restore => NavigationSection.Restore,
            Flow.Save when _restoreAppsToSave is not null => NavigationSection.Restore,
            _ => NavigationSection.Library,
        },
    };

    public string NavigationTitle => Step switch
    {
        WizardStep.Start => Loc.Get("Nav_Home"),
        WizardStep.Later => Loc.Get("Nav_Library"),
        _ => StepCaption,
    };

    public string ServiceTitle => Loc.Get(
        OperatingSystem.IsMacOS() ? "Service_MacTitle"
        : OperatingSystem.IsLinux() ? "Service_LinuxTitle"
        : "Service_Title");

    public string ServiceBody => Loc.Get(
        OperatingSystem.IsMacOS() ? "Service_MacBody"
        : OperatingSystem.IsLinux() ? "Service_LinuxBody"
        : "Service_Body");

    public string ServiceHelp => Loc.Get(
        OperatingSystem.IsMacOS() ? "Service_MacHelp"
        : OperatingSystem.IsLinux() ? "Service_LinuxHelp"
        : "Help_AppleDevices");

    public bool ShowGetAppleDevices => OperatingSystem.IsWindows();

    public Func<Task<string?>>? FolderPicker { get; set; }

    [ObservableProperty]
    public partial WizardStep Step { get; set; }

    [ObservableProperty]
    public partial Flow Flow { get; set; }

    [ObservableProperty]
    public partial DeviceItemViewModel? Source { get; set; }

    [ObservableProperty]
    public partial DeviceItemViewModel? Target { get; set; }

    public bool IsStartStep => Step == WizardStep.Start;

    public bool IsLaterStep => Step == WizardStep.Later;

    public bool IsSourceStep => Step == WizardStep.Source;

    public bool IsAppsStep => Step == WizardStep.Apps;

    public bool IsTargetStep => Step == WizardStep.Target;

    public bool IsInstallStep => Step == WizardStep.Install;

    /// <summary>Source and target steps share one device list view.</summary>
    public bool IsDeviceStep => Step is WizardStep.Source or WizardStep.Target;

    private WizardStep[] FlowSteps => _resumeDownloads is not null ? ResumeSteps : Flow switch
    {
        Flow.Save => SaveSteps,
        Flow.InstallSaved => InstallSavedSteps,
        Flow.Restore => RestoreSteps,
        _ => NowSteps,
    };

    public int StepCount => Step is WizardStep.Start or WizardStep.Later ? 0 : FlowSteps.Length;

    public int StepIndex => Array.IndexOf(FlowSteps, Step);

    public bool ShowStepProgress => StepCount > 0;

    public double StepProgress => ShowStepProgress ? (StepIndex + 1) * 100.0 / StepCount : 0;

    public string StepCaption => ShowStepProgress
        ? Loc.Format("Steps_Progress", StepIndex + 1, StepCount, StepName)
        : "";

    public bool PrimaryShowsForward => !Install.IsRunning;

    private string StepName => Step switch
    {
        WizardStep.Source when Flow is Flow.Now or Flow.Save => Loc.Get("Step_OldIPhone"),
        WizardStep.Source => Loc.Get("Step_YourIPhone"),
        WizardStep.Target => Loc.Get("Step_NewIPhone"),
        WizardStep.Apps => Loc.Get("Step_Apps"),
        WizardStep.Install when Flow == Flow.Save => Loc.Get("Step_Save"),
        _ => Loc.Get("Step_Install"),
    };

    // Start and Later --------------------------------------------------------------------

    public bool CanDownload => !IsToolMissing;

    public string NowSubtitle => IsToolMissing ? Loc.Get("Choice_ToolMissing") : Loc.Get("Start_NowSubtitle");

    public string RestoreSubtitle => IsToolMissing ? Loc.Get("Choice_ToolMissing") : Loc.Get("Start_RestoreSubtitle");

    public string LaterSubtitle => Library.HasApps ? Loc.Plural("Start_SavedCount", Library.Count) : Loc.Get("Start_LaterSubtitle");

    public bool LaterSubtitleIsAccent => Library.HasApps;

    public string SaveSubtitle => IsToolMissing ? Loc.Get("Choice_ToolMissing") : Loc.Get("Later_SaveSubtitle");

    public bool CanInstallSaved => Library.HasApps && Library.FolderExists;

    public string InstallSavedSubtitle =>
        !Library.FolderExists && !string.IsNullOrEmpty(Services.Settings.Current.DownloadDirectory) ? Loc.Get("Later_FolderMissing")
        : Library.HasApps ? $"{Loc.Plural("Apps_Count", Library.Count)}  ·  {Format.Bytes(Library.TotalBytes)}"
        : Loc.Get("Later_SaveFirst");

    // Device steps -----------------------------------------------------------------------

    public string DeviceStepTitle => (Flow, Step) switch
    {
        (Flow.Save, WizardStep.Source) => Loc.Get("Old_Title"),
        (Flow.InstallSaved, WizardStep.Target) => Loc.Get("New_Title"),
        (Flow.Restore, WizardStep.Source) => Loc.Get("Restore_DeviceTitle"),
        (_, WizardStep.Target) => Loc.Get("Target_Title"),
        _ => Loc.Get("Source_Title"),
    };

    public string DeviceStepSubtitle => (Flow, Step) switch
    {
        (Flow.InstallSaved, WizardStep.Target) => Loc.Get("New_Subtitle"),
        (Flow.Restore, WizardStep.Source) => Loc.Get("Restore_DeviceSubtitle"),
        (_, WizardStep.Target) => Loc.Get("Target_Subtitle"),
        _ => Loc.Get("Source_Subtitle"),
    };

    public string DeviceStepTone => Flow switch
    {
        Flow.Save => "Indigo",
        Flow.InstallSaved => "Teal",
        _ => IsTargetStep ? "Teal" : "Blue",
    };

    // Apps step --------------------------------------------------------------------------

    /// <summary>The apps on the source iPhone, saved on this PC, or owned in the purchase history.</summary>
    public AppListViewModel AppList => Flow switch
    {
        Flow.InstallSaved => Saved,
        Flow.Restore => Restore,
        _ => Apps,
    };

    public string AppsTitle => Loc.Get(Flow == Flow.Restore ? "Restore_AppsTitle" : "Apps_Title");

    public string AppsSubtitle => Flow switch
    {
        Flow.InstallSaved => Loc.Format("Saved_Subtitle", Target?.Name ?? "iPhone"),
        Flow.Save => Source is null ? "" : Loc.Format("Apps_SubtitleSave", Source.Name),
        Flow.Restore => Loc.Format("Restore_AppsSubtitle", Source?.Name ?? "iPhone"),
        _ => Source is null ? "" : Loc.Format("Apps_Subtitle", Source.Name),
    };

    public bool ShowStorefrontStatus => IsAppsStep && Flow is Flow.Now or Flow.Save && Apps.ShowStorefrontStatus;

    public bool ShowRestoreSignIn => IsAppsStep && Flow == Flow.Restore && !Account.IsSignedIn;

    public bool ShowRestoreContent => !ShowRestoreSignIn;

    public bool ShowSaveRestoreApps => IsAppsStep && Flow == Flow.Restore && Account.IsSignedIn && Restore.ShowList;

    private bool CanSaveRestoreApps => ShowSaveRestoreApps && Restore.HasSelection && !Install.IsRunning;

    // Install step -----------------------------------------------------------------------

    private bool NeedsSignIn => Flow != Flow.InstallSaved;

    private int SelectedCount => _resumeDownloads?.Count ?? _restoreAppsToSave?.Count
        ?? (Flow == Flow.InstallSaved ? Saved.SelectedCount : AppList.SelectedCount);

    private bool AllDone => Install.FailedCount == 0 && !Install.WasCanceled;

    public string InstallTitle => (Flow, Install.State) switch
    {
        (Flow.Save, InstallState.Running) => Loc.Get("Save_Title_Running"),
        (Flow.Save, InstallState.Finished) when Install.WasCanceled => Loc.Get("Save_Title_Stopped"),
        (Flow.Save, InstallState.Finished) when Install.FailedCount == 0 => Loc.Get("Save_Title_Done"),
        (Flow.Save, InstallState.Finished) => Loc.Get("Save_Title_Problems"),
        (_, InstallState.Running) => Loc.Get("Install_Title_Running"),
        (_, InstallState.Finished) when Install.WasCanceled => Loc.Get("Install_Title_Stopped"),
        (_, InstallState.Finished) when Install.FailedCount == 0 => Loc.Get("Install_Title_Done"),
        (_, InstallState.Finished) => Loc.Get("Install_Title_Problems"),
        _ when NeedsSignIn && !Account.IsSignedIn => Loc.Get("Install_Title_SignIn"),
        (Flow.Save, _) => Loc.Get("Save_Title_Ready"),
        _ => Loc.Get("Install_Title_Ready"),
    };

    public string InstallSubtitle => (Flow, Install.State) switch
    {
        (Flow.Save, InstallState.Running) => Loc.Get("Save_Subtitle_Running"),
        (Flow.Save, InstallState.Finished) when AllDone => Loc.Format("Save_Subtitle_Done", Loc.Plural("Apps_Count", Install.CompletedCount)),
        (Flow.Save, InstallState.Finished) => Loc.Format("Save_Subtitle_Problems", Install.CompletedCount, Install.Items.Count - Install.CompletedCount),
        (_, InstallState.Running) => Loc.Format("Install_Subtitle_Running", Install.CompletedCount + Install.FailedCount, Install.Items.Count, Install.TargetName),
        (_, InstallState.Finished) when AllDone => Loc.Format("Install_Subtitle_Done", Loc.Plural("Apps_Count", Install.CompletedCount), Install.TargetName),
        (_, InstallState.Finished) => Loc.Format("Install_Subtitle_Problems", Install.CompletedCount, Install.Items.Count - Install.CompletedCount),
        _ when NeedsSignIn && !Account.IsSignedIn => Loc.Get(Flow == Flow.Save ? "Save_Subtitle_SignIn" : "Install_Subtitle_SignIn"),
        (Flow.Save, _) => Loc.Format("Save_Subtitle_Ready", Loc.Plural("Apps_Count", SelectedCount)),
        (Flow.InstallSaved, _) => Loc.Format("InstallSaved_Subtitle_Ready", Loc.Plural("Apps_Count", SelectedCount), Target?.Name ?? "iPhone"),
        _ => Loc.Format("Install_Subtitle_Ready", Loc.Plural("Apps_Count", SelectedCount), Target?.Name ?? "iPhone"),
    };

    public string InstallGlyph => Install.State switch
    {
        InstallState.Finished when AllDone => "",
        InstallState.Finished => "",
        _ when NeedsSignIn && !Account.IsSignedIn && Install.IsReady => "",
        _ when Flow == Flow.InstallSaved => "",
        _ => "",
    };

    public string InstallTone => Install.State switch
    {
        InstallState.Finished when AllDone => "Green",
        InstallState.Finished => "Orange",
        _ when NeedsSignIn && !Account.IsSignedIn && Install.IsReady => "Indigo",
        _ => Flow switch
        {
            Flow.Save => "Indigo",
            Flow.InstallSaved => "Teal",
            _ => "Blue",
        },
    };

    /// <summary>Overall progress for the ring around the hero badge; -1 hides the ring.</summary>
    public double InstallRingProgress => Install.IsRunning ? Install.OverallProgress : -1;

    public bool InstallGlyphIsSuccess => Install.IsFinished && AllDone;

    public bool InstallGlyphIsWarning => Install.IsFinished && !AllDone;

    public bool InstallGlyphIsNormal => !InstallGlyphIsSuccess && !InstallGlyphIsWarning;

    public bool ShowSignInPanel => ShowRestoreSignIn || IsInstallStep && Install.IsReady && NeedsSignIn && !Account.IsSignedIn;

    public bool ShowInstallSummary => IsInstallStep && Install.IsReady && (!NeedsSignIn || Account.IsSignedIn);

    public bool ShowOptions => Flow != Flow.InstallSaved && _resumeDownloads is null && _restoreAppsToSave is null;

    public bool ShowVersionOption => Flow is Flow.Now or Flow.Save;

    public bool ShowFreeOption => Flow is Flow.Now or Flow.Save;

    public bool ShowKeepOption => Flow is Flow.Now or Flow.Restore;

    public bool ShowSummaryTo => Flow != Flow.Save;

    public bool ShowSummaryFolder => Flow == Flow.Save;

    public bool ShowSignOut => NeedsSignIn;

    public string SummaryFrom => _resumeDownloads is not null ? Loc.Get("Summary_ThisPc") : Flow switch
    {
        Flow.InstallSaved => Loc.Get("Summary_ThisPc"),
        Flow.Restore => Loc.Get("Summary_Purchases"),
        Flow.Save when _restoreAppsToSave is not null => Loc.Get("Summary_Purchases"),
        _ => Source?.Name ?? "—",
    };

    public string SummaryTo => Target?.Name ?? "—";

    public string SummaryApps => Loc.Plural("Apps_Count", SelectedCount);

    public string SummaryAccount => Flow == Flow.InstallSaved
        ? SavedAccounts.Count switch
        {
            0 => "—",
            1 => SavedAccounts[0],
            var n => Loc.Plural("Summary_Accounts", n),
        }
        : Account.Email ?? "";

    public string InstallFootnote => Flow switch
    {
        Flow.InstallSaved => Loc.Format("InstallSaved_Footnote", SavedAccountPhrase),
        Flow.Save => Loc.Get("Save_Footnote"),
        Flow.Restore => Loc.Get("Restore_InstallFootnote"),
        _ => Loc.Get("Now_Footnote"),
    };

    /// <summary>"When your new iPhone arrives": shown after apps were saved.</summary>
    public bool ShowSaveDoneCard => IsInstallStep && Flow == Flow.Save && Install.IsFinished && Install.CompletedCount > 0;

    public string SaveDoneStep1 => Loc.Format("SaveDone_Step1", string.IsNullOrEmpty(Account.Email) ? Loc.Get("SaveDone_YourAccount") : Account.Email);

    public string SaveDoneFootnote => Loc.Format("SaveDone_Footnote", Library.FolderName);

    /// <summary>The Apple Account reminder after installing saved apps.</summary>
    public bool ShowAccountCard => IsInstallStep && Flow == Flow.InstallSaved && Install.IsFinished && Install.CompletedCount > 0;

    public string AccountCardText => Loc.Format("InstallSaved_AccountCard", SavedAccountPhrase);

    public string FolderDisplay => Library.FolderDisplay;

    private List<string> SavedAccounts => Saved.SelectedApps
        .Select(a => a.PurchaserAppleId).Where(a => !string.IsNullOrEmpty(a)).Select(a => a!)
        .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private string SavedAccountPhrase => SavedAccounts.Count == 1 ? SavedAccounts[0] : Loc.Get("InstallSaved_TheirAccount");

    // Footer -----------------------------------------------------------------------------

    public bool ShowBack => Step != WizardStep.Start && !(IsInstallStep && !Install.IsReady);

    public string BackText => Loc.Get("Footer_BackText");

    public string PrimaryText => Step switch
    {
        WizardStep.Install => Install.State switch
        {
            InstallState.Running => Loc.Get("Footer_Stop"),
            InstallState.Finished => Loc.Get("Footer_Done"),
            _ when _restoreAppsToSave is not null => Loc.Get("Restore_SaveIpa"),
            _ => Loc.Get(Flow == Flow.Save ? "Footer_Save" : "Footer_Install"),
        },
        _ => Loc.Get("Footer_Continue"),
    };

    public bool IsPrimaryEnabled => Step switch
    {
        WizardStep.Source => Source?.IsReady == true,
        WizardStep.Apps => AppList.HasSelection && !AppList.IsLoading && (Flow != Flow.Restore || Account.IsSignedIn),
        WizardStep.Target => Target?.IsReady == true && (Flow == Flow.InstallSaved || !IsSource(Target)),
        WizardStep.Install => Install.State != InstallState.Ready || Flow switch
        {
            Flow.Save => Account.IsSignedIn && (_resumeDownloads is null || _resumeDownloads.Count > 0),
            Flow.InstallSaved => Target?.IsReady == true,
            _ => Account.IsSignedIn && Target?.IsReady == true,
        },
        _ => false,
    };

    /// <summary>The start screens navigate by their rows; the sign-in form has its own button.</summary>
    public bool ShowPrimary => Step is not (WizardStep.Start or WizardStep.Later) && !ShowSignInPanel;

    public bool ShowSecondary => IsInstallStep && Install.IsFinished && Install.RetryableCount > 0;

    public string SecondaryText => Loc.Get("Footer_Retry");

    public string FooterHint => Step switch
    {
        WizardStep.Start => Loc.Get("Start_Footer"),
        WizardStep.Apps when ShowRestoreSignIn => "",
        WizardStep.Apps => AppList.SelectionSummary,
        WizardStep.Target when Flow == Flow.Now && Target is not null && IsSource(Target) => Loc.Get("Target_SameDevice"),
        WizardStep.Install when Install.IsReady && Flow != Flow.Save && Target?.IsReady != true => Loc.Get("Install_TargetMissing"),
        _ => "",
    };

    public bool HasFooterHint => FooterHint.Length > 0;

    // Commands ---------------------------------------------------------------------------

    [RelayCommand]
    private void TransferNow()
    {
        if (IsToolMissing)
            return;
        Begin(Flow.Now, WizardStep.Source);
    }

    [RelayCommand]
    private void RestoreApps()
    {
        if (IsToolMissing)
            return;
        Source = null;
        Target = null;
        Begin(Flow.Restore, WizardStep.Source);
    }

    [RelayCommand]
    private async Task TransferLater()
    {
        _resumeDownloads = null;
        _restoreAppsToSave = null;
        RefreshPending();
        Step = WizardStep.Later;
        RefreshAll();
        await Library.RefreshAsync();
    }

    [RelayCommand]
    private void SaveApps()
    {
        if (IsToolMissing)
            return;
        Source = null;
        Target = null;
        Begin(Flow.Save, WizardStep.Source);
    }

    [RelayCommand(CanExecute = nameof(CanSaveRestoreApps))]
    private void SaveRestoreApps()
    {
        if (!CanSaveRestoreApps)
            return;

        Install.Reset();
        _restoreAppsToSave = Restore.SelectedApps;
        Flow = Flow.Save;
        Step = WizardStep.Install;
    }

    [RelayCommand]
    private void InstallSavedApps()
    {
        if (!CanInstallSaved)
            return;
        Source = null;
        Target = null;
        Begin(Flow.InstallSaved, WizardStep.Target);
    }

    [RelayCommand]
    private void OpenFolder() => Library.OpenFolder();

    [RelayCommand]
    private async Task ChangeFolderAsync()
    {
        if (FolderPicker is null || await FolderPicker() is not { Length: > 0 } folder)
            return;
        Library.ChangeFolder(folder);
        await Library.RefreshAsync();
        RefreshPending();
        if (_resumeDownloads is not null && Install.IsReady)
            _resumeDownloads = TransferRunner.ScanPending(Services.DownloadDirectory);
        RefreshAll();
    }

    public void RefreshLocalization()
    {
        RefreshAll();
        OnPropertyChanged((string?)null);
        Devices.RefreshLocalization();
        Apps.RefreshLocalization();
        Restore.RefreshLocalization();
        Saved.RefreshLocalization();
        Account.RefreshLocalization();
        Install.RefreshLocalization();
        Library.RefreshLocalization();
        _ = Library.RefreshAsync();
    }

    // Concurrent execution stays allowed: "Install" runs for the whole transfer and the same
    // button must remain clickable as "Stop".
    [RelayCommand(AllowConcurrentExecutions = true, CanExecute = nameof(IsPrimaryEnabled))]
    private async Task PrimaryAsync()
    {
        switch (Step)
        {
            case WizardStep.Source when Source?.IsReady == true:
                Step = WizardStep.Apps;
                if (Flow == Flow.Restore)
                {
                    Target = Source;
                    await LoadRestoreAppsAsync();
                }
                else
                {
                    var load = Apps.LoadAsync(Source);
                    if (Flow == Flow.Save)
                        await Library.RefreshAsync();
                    await load;
                    Apps.ShowSaved(Flow == Flow.Save ? Library.Scan : null);
                }
                break;
            case WizardStep.Target when Flow == Flow.InstallSaved && Target is not null:
                Step = WizardStep.Apps;
                await LoadSavedAsync();
                break;
            case WizardStep.Target:
                Step = WizardStep.Install;
                break;
            case WizardStep.Apps:
                Step = Flow == Flow.Now ? WizardStep.Target : WizardStep.Install;
                break;
            case WizardStep.Install when Install.IsRunning:
                Install.Cancel();
                break;
            case WizardStep.Install when Install.IsFinished:
                Finish();
                break;
            case WizardStep.Install when Flow == Flow.Save:
                if (_resumeDownloads is { } pending)
                    await Install.StartResumeAsync(pending);
                else if (_restoreAppsToSave is { } restoreApps)
                    await Install.StartSaveFromRestoreAsync(restoreApps);
                else
                    await Install.StartSaveAsync(Apps.SelectedApps);
                await Library.RefreshAsync();
                RefreshPending();
                break;
            case WizardStep.Install when Flow == Flow.InstallSaved && Target is not null:
                await Install.StartInstallSavedAsync(Saved.SelectedApps, Target);
                break;
            case WizardStep.Install when Flow == Flow.Restore && Target is not null:
                await Install.StartRestoreAsync(Restore.SelectedApps, Target);
                break;
            case WizardStep.Install when Target is not null:
                await Install.StartAsync(Apps.SelectedApps, Target);
                break;
        }

        RefreshAll();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SecondaryAsync()
    {
        if (NeedsSignIn && !Account.IsSignedIn)
            Install.PrepareRetryAfterSignIn();
        else
            await Install.RetryAsync();
        if (Flow == Flow.Save)
        {
            await Library.RefreshAsync();
            RefreshPending();
        }
        RefreshAll();
    }

    [RelayCommand]
    private void Back()
    {
        // Leaving the install step drops a pending "retry after sign-in": the selection may change.
        if (IsInstallStep && Install.IsReady)
        {
            Install.Reset();
            if (_resumeDownloads is not null)
            {
                _resumeDownloads = null;
                Step = WizardStep.Later;
                return;
            }
            if (_restoreAppsToSave is not null)
            {
                ReturnToRestoreApps();
                return;
            }
        }
        Step = (Flow, Step) switch
        {
            (_, WizardStep.Later) => WizardStep.Start,
            (Flow.Now, WizardStep.Source) or (Flow.Restore, WizardStep.Source) => WizardStep.Start,
            (Flow.Save, WizardStep.Source) or (Flow.InstallSaved, WizardStep.Target) => WizardStep.Later,
            (Flow.InstallSaved, WizardStep.Apps) => WizardStep.Target,
            (_, WizardStep.Apps) => WizardStep.Source,
            (Flow.Now, WizardStep.Target) => WizardStep.Apps,
            (Flow.Now, WizardStep.Install) when Install.IsReady => WizardStep.Target,
            (_, WizardStep.Install) when Install.IsReady => WizardStep.Apps,
            _ => Step,
        };
        RefreshAll();
        if (Step is WizardStep.Start or WizardStep.Later)
            _ = Library.RefreshAsync();
    }

    [RelayCommand]
    private void ChooseDevice(DeviceItemViewModel? device)
    {
        if (device is null || !device.IsReady)
            return;
        if (IsSourceStep)
        {
            Source = device;
            if (Flow == Flow.Restore)
                Target = device;
        }
        else if (IsTargetStep && (Flow == Flow.InstallSaved || !IsSource(device)))
            Target = device;
        RefreshAll();
    }

    [RelayCommand]
    private async Task RetryApps()
    {
        if (Flow == Flow.InstallSaved)
            await LoadSavedAsync();
        else if (Flow == Flow.Restore)
            await LoadRestoreAppsAsync();
        else if (Source is not null)
        {
            await Apps.LoadAsync(Source);
            Apps.ShowSaved(Flow == Flow.Save ? Library.Scan : null);
        }
    }

    private void Begin(Flow flow, WizardStep first, IReadOnlyList<PendingDownload>? resumeDownloads = null)
    {
        Install.Reset();
        Apps.ClearSelection();
        Restore.Reset();
        Saved.Reset();
        _resumeDownloads = resumeDownloads;
        _restoreAppsToSave = null;
        Flow = flow;
        Step = first;
        AutoSelect();
        RefreshAll();
    }

    private void ReturnToRestoreApps()
    {
        _restoreAppsToSave = null;
        Flow = Flow.Restore;
        Step = WizardStep.Apps;
        if (Account.IsSignedIn)
            _ = LoadRestoreAppsAsync();
    }

    /// <summary>Returns to the relevant screen and refreshes the library after the operation.</summary>
    private void Finish()
    {
        Install.Reset();
        if (_restoreAppsToSave is not null)
            ReturnToRestoreApps();
        else
        {
            Apps.ClearSelection();
            Restore.Reset();
            Saved.Reset();
            _resumeDownloads = null;
            Step = Flow is Flow.Now or Flow.Restore ? WizardStep.Start : WizardStep.Later;
        }
        _ = Library.RefreshAsync();
        RefreshPending();
    }

    /// <summary>Interrupted downloads from a previous run, resumable after restart.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingDownloads))]
    public partial int PendingDownloadCount { get; set; }

    public bool HasPendingDownloads => PendingDownloadCount > 0 && !IsToolMissing;

    private void RefreshPending() => PendingDownloadCount = TransferRunner.ScanPending(Services.DownloadDirectory).Count;

    /// <summary>Clears per-account lists after switching Apple Account so they reload for the new session.</summary>
    public void NotifyAccountSwitched()
    {
        Restore.Reset();
        Saved.Reset();
        RefreshAll();
    }

    [RelayCommand]
    private async Task ResumePendingAsync()
    {
        if (!IsLaterStep || Install.IsRunning || IsToolMissing)
            return;
        var pending = TransferRunner.ScanPending(Services.DownloadDirectory);
        PendingDownloadCount = pending.Count;
        if (pending.Count == 0)
            return;

        Source = null;
        Target = null;
        Begin(Flow.Save, WizardStep.Install, pending);
        if (Account.IsSignedIn)
            await PrimaryAsync();
    }

    private async Task LoadSavedAsync()
    {
        // The iPhone may be unplugged while the folder is scanned; keep the one the user chose.
        var target = Target;
        if (target is null)
            return;
        Saved.ShowLoading();
        await Library.RefreshAsync();
        if (Step != WizardStep.Apps || Flow != Flow.InstallSaved)
            return;
        await Saved.LoadAsync(target, Library.Scan, Library.Folder);
        RefreshAll();
    }

    private async Task LoadRestoreAppsAsync()
    {
        if (Flow != Flow.Restore || Step != WizardStep.Apps || Source is null || !Account.IsSignedIn)
            return;
        await Restore.LoadAsync(Source);
        if (Restore.NeedsSignIn)
            Account.MarkSessionExpired();
        RefreshAll();
    }

    partial void OnStepChanged(WizardStep value)
    {
        if (value is WizardStep.Source or WizardStep.Target)
            AutoSelect();
        RefreshAll();
    }

    partial void OnFlowChanged(Flow value) => OnPropertyChanged(nameof(AppList));

    private string? _sourceUdid;
    private string? _targetUdid;

    partial void OnSourceChanged(DeviceItemViewModel? value)
    {
        if (value is not null)
            _sourceUdid = value.Udid;
    }

    partial void OnTargetChanged(DeviceItemViewModel? value)
    {
        if (value is not null)
            _targetUdid = value.Udid;
    }

    private void OnDevicesChanged()
    {
        if (Source is not null && Devices.Find(Source.Udid) is null && IsSourceStep)
            Source = null;
        if (Target is not null && Devices.Find(Target.Udid) is null)
            Target = null;
        if (Target is null && Step is WizardStep.Apps or WizardStep.Install && _targetUdid is not null && Flow != Flow.Save
            && Devices.Find(_targetUdid) is { IsReady: true } back)
            Target = back;
        if (Source is null && Step is WizardStep.Apps or WizardStep.Install && _sourceUdid is not null && Flow != Flow.InstallSaved
            && Devices.Find(_sourceUdid) is { IsReady: true } again)
        {
            Source = again;
            if (Flow == Flow.Restore)
                Target = again;
        }
        AutoSelect();
        RefreshAll();
    }

    private void AutoSelect()
    {
        var ready = Devices.Devices.Where(d => d.IsReady).ToList();
        if (IsSourceStep && Source is null && ready.Count > 0)
            Source = ready[0];
        // With several iPhones plugged in, the new one is most likely the one on the newest iOS.
        if (IsTargetStep && Flow == Flow.InstallSaved && Target is null)
            Target = ready.OrderByDescending(d => d.OsVersion, Comparer<string>.Create(SavedAppLibrary.CompareVersions)).FirstOrDefault();
        else if (IsTargetStep && (Target is null || IsSource(Target)))
            Target = ready.FirstOrDefault(d => !IsSource(d));
    }

    private void UpdateDeviceFlags()
    {
        foreach (var device in Devices.Devices)
        {
            device.IsSourceDevice = IsTargetStep && Flow == Flow.Now && IsSource(device);
            device.IsChosen = (IsSourceStep && device.Udid == Source?.Udid) || (IsTargetStep && device.Udid == Target?.Udid);
        }
    }

    /// <summary>Compares by UDID: a replugged iPhone comes back as a new list item.</summary>
    private bool IsSource(DeviceItemViewModel? device) => device is not null && device.Udid == Source?.Udid;

    private void OnChildChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender == Install && e.PropertyName == nameof(InstallViewModel.State) && Install.IsFinished && Install.NeedsSignIn)
            Account.MarkSessionExpired();
        if (sender == Account && e.PropertyName == nameof(AccountViewModel.State) && IsAppsStep)
        {
            if (Flow is Flow.Now or Flow.Save)
                Apps.CheckStorefront();
            else if (Flow == Flow.Restore)
            {
                Restore.Reset();
                if (Account.IsSignedIn)
                    _ = LoadRestoreAppsAsync();
            }
        }
        RefreshAll();
    }

    private static readonly string[] Derived =
    [
        nameof(IsStartStep), nameof(IsLaterStep), nameof(IsSourceStep), nameof(IsAppsStep), nameof(IsTargetStep), nameof(IsInstallStep),
        nameof(IsDeviceStep), nameof(AppList), nameof(CanNavigate), nameof(NavigationSection), nameof(NavigationTitle), nameof(ServiceTitle), nameof(ServiceBody), nameof(ServiceHelp), nameof(StepCount), nameof(StepIndex), nameof(ShowStepProgress), nameof(StepCaption), nameof(StepProgress), nameof(PrimaryShowsForward), nameof(CanDownload), nameof(NowSubtitle), nameof(RestoreSubtitle), nameof(LaterSubtitle), nameof(LaterSubtitleIsAccent),
        nameof(SaveSubtitle), nameof(CanInstallSaved), nameof(InstallSavedSubtitle), nameof(FolderDisplay),
        nameof(DeviceStepTitle), nameof(DeviceStepSubtitle), nameof(DeviceStepTone), nameof(AppsTitle), nameof(AppsSubtitle), nameof(ShowStorefrontStatus), nameof(ShowRestoreSignIn), nameof(ShowRestoreContent), nameof(ShowSaveRestoreApps),
        nameof(InstallTitle), nameof(InstallSubtitle), nameof(InstallGlyph), nameof(InstallTone), nameof(InstallRingProgress),
        nameof(InstallGlyphIsSuccess), nameof(InstallGlyphIsWarning), nameof(InstallGlyphIsNormal),
        nameof(ShowSignInPanel), nameof(ShowInstallSummary), nameof(ShowOptions), nameof(ShowVersionOption), nameof(ShowFreeOption), nameof(ShowKeepOption), nameof(ShowSummaryTo),
        nameof(ShowSummaryFolder), nameof(ShowSignOut), nameof(SummaryFrom), nameof(SummaryTo), nameof(SummaryApps), nameof(SummaryAccount),
        nameof(InstallFootnote), nameof(ShowSaveDoneCard), nameof(SaveDoneStep1), nameof(SaveDoneFootnote), nameof(ShowAccountCard),
        nameof(AccountCardText), nameof(ShowBack), nameof(BackText), nameof(PrimaryText), nameof(IsPrimaryEnabled), nameof(ShowPrimary),
        nameof(ShowSecondary), nameof(FooterHint), nameof(HasFooterHint),
    ];

    private void RefreshAll()
    {
        UpdateDeviceFlags();
        foreach (var name in Derived)
            OnPropertyChanged(name);
        PrimaryCommand.NotifyCanExecuteChanged();
        SaveRestoreAppsCommand.NotifyCanExecuteChanged();
    }
}
