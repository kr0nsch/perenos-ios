using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Perenos.Core;
using Perenos.Core.Devices;
using Perenos.Core.Library;
using Perenos.Core.Transfer;
using Perenos.Services;

namespace Perenos.ViewModels;

public enum InstallState
{
    Ready,
    Running,
    Finished,
}

/// <summary>
/// The last step of every flow: download and install (Transfer Now), download only (saving for
/// later) or install saved files (installing later), with per-app progress.
/// </summary>
public sealed partial class InstallViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly IconCache _icons;
    private readonly IUiDispatcher _dispatcher;
    private readonly Dictionary<string, SavedApp> _saved = new(StringComparer.Ordinal);
    private CancellationTokenSource? _run;
    private int _runGeneration;
    private string? _targetUdid;
    private IReadOnlyDictionary<string, PendingDownload>? _pending;
    private string? _resumeDirectory;
    private bool _saveFromRestore;

    public InstallViewModel(AppServices services, IconCache icons, IUiDispatcher dispatcher)
    {
        _services = services;
        _icons = icons;
        _dispatcher = dispatcher;
    }

    public ObservableCollection<TransferItemViewModel> Items { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReady), nameof(IsRunning), nameof(IsFinished), nameof(ShowItems))]
    [NotifyPropertyChangedFor(nameof(DisplayedItems), nameof(CanFilterProblems), nameof(ProblemFilterText), nameof(RetryableCount), nameof(PercentText), nameof(ProgressValue))]
    public partial InstallState State { get; set; }

    partial void OnStateChanged(InstallState value)
    {
        if (value != InstallState.Finished) ProblemsOnly = false;
        if (value != InstallState.Running) IsStopping = false;
    }

    [ObservableProperty]
    public partial bool IsStopping { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayedItems), nameof(ProblemFilterText))]
    public partial bool ProblemsOnly { get; private set; }

    public bool CanFilterProblems => IsFinished && CompletedCount > 0 && RetryableCount > 0;

    // Filter the presentation only. Retry and the totals always use the full queue.
    public IReadOnlyList<TransferItemViewModel> DisplayedItems => ProblemsOnly && CanFilterProblems
        ? Items.Where(item => item.CanRetry).ToList()
        : Items;

    public string ProblemFilterText => ProblemsOnly ? Loc.Format("Results_ShowAll", Items.Count)
        : Loc.Format("Results_ShowProblems", RetryableCount);

    [RelayCommand]
    private void ToggleProblems()
    {
        if (CanFilterProblems) ProblemsOnly = !ProblemsOnly;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PercentText), nameof(ProgressValue))]
    public partial double OverallProgress { get; set; }

    // The engine reports 0..100. Reserve 100% for reconciled final states.
    public double ProgressValue => Math.Clamp(OverallProgress, 0, IsRunning ? 99 : 100);

    public string PercentText => $"{(int)ProgressValue}%";

    [ObservableProperty]
    public partial int CompletedCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFailures))]
    public partial int FailedCount { get; set; }

    [ObservableProperty]
    public partial bool WasCanceled { get; set; }

    [ObservableProperty]
    public partial string TargetName { get; set; } = "iPhone";

    /// <summary>Which kind of run the items belong to.</summary>
    public Flow Flow { get; private set; }

    public bool IsReady => State == InstallState.Ready;

    public bool IsRunning => State == InstallState.Running;

    public bool IsFinished => State == InstallState.Finished;

    public bool ShowItems => State != InstallState.Ready;

    public bool HasFailures => FailedCount > 0;

    public int RetryableCount => Items.Count(i => i.CanRetry);

    /// <summary>Apple ended the session during the run; the user must sign in before retrying.</summary>
    public bool NeedsSignIn => Items.Any(i => i.Failure == TransferFailure.NotSignedIn);

    private bool _retryPending;

    public bool UseLatestVersion
    {
        get => _services.Settings.Current.VersionPolicy == VersionPolicy.Latest;
        set => UpdateSetting(s => s.VersionPolicy = value ? VersionPolicy.Latest : VersionPolicy.SameAsSource);
    }

    public bool UseSourceVersion
    {
        get => !UseLatestVersion;
        set => UseLatestVersion = !value;
    }

    public bool AcquireFreeLicenses
    {
        get => _services.Settings.Current.AcquireFreeLicenses;
        set => UpdateSetting(s => s.AcquireFreeLicenses = value);
    }

    public bool KeepDownloads
    {
        get => _services.Settings.Current.KeepDownloads;
        set => UpdateSetting(s => s.KeepDownloads = value);
    }

    /// <summary>Transfer Now: download from the App Store and install on <paramref name="target"/>.</summary>
    public Task StartAsync(IReadOnlyList<InstalledApp> apps, DeviceItemViewModel target) => BeginAsync(Flow.Now, apps, target);

    /// <summary>Restore owned apps on the same iPhone, always using their latest App Store versions.</summary>
    public Task StartRestoreAsync(IReadOnlyList<InstalledApp> apps, DeviceItemViewModel target) => BeginAsync(Flow.Restore, apps, target);

    /// <summary>Transfer Later, part one: download into the saved-apps folder.</summary>
    public Task StartSaveAsync(IReadOnlyList<InstalledApp> apps) => BeginAsync(Flow.Save, apps, null);

    /// <summary>Saves the builds chosen for restoration using the account's existing licenses.</summary>
    public Task StartSaveFromRestoreAsync(IReadOnlyList<InstalledApp> apps) => BeginAsync(Flow.Save, apps, null, saveFromRestore: true);

    /// <summary>Continues interrupted downloads, reusing partial files when the build is known.</summary>
    public Task StartResumeAsync(IReadOnlyList<PendingDownload> pending) =>
        BeginAsync(Flow.Save, pending.Select(p => p.ToInstalledApp()).ToList(), null, pending);

    /// <summary>Transfer Later, part two: install saved files on <paramref name="target"/>; no sign-in needed.</summary>
    public Task StartInstallSavedAsync(IReadOnlyList<SavedApp> apps, DeviceItemViewModel target)
    {
        _saved.Clear();
        foreach (var app in apps)
            _saved[app.BundleId] = app;
        return BeginAsync(Flow.InstallSaved, apps.Select(a => a.ToInstalledApp()).ToList(), target);
    }

    public Task RetryAsync()
    {
        if (IsRunning)
            return Task.CompletedTask;
        var retry = Items.Where(i => i.CanRetry).Select(i => i.App).ToList();
        if (retry.Count == 0 || (_targetUdid is null && Flow != Flow.Save))
            return Task.CompletedTask;
        _run?.Cancel();
        return RunAsync(retry, generation: ++_runGeneration);
    }

    private async Task BeginAsync(Flow flow, IReadOnlyList<InstalledApp> apps, DeviceItemViewModel? target,
        IReadOnlyList<PendingDownload>? pending = null, bool saveFromRestore = false)
    {
        var generation = ++_runGeneration;
        _run?.Cancel();
        _targetUdid = target?.Udid;
        TargetName = target?.Name ?? "iPhone";
        if (_retryPending && Flow == flow)
        {
            _retryPending = false;
            await RetryAsync();
            return;
        }

        _retryPending = false;
        Flow = flow;
        _pending = pending?.ToDictionary(entry => entry.ToInstalledApp().PackageKey);
        _resumeDirectory = pending is null ? null : _services.DownloadDirectory;
        _saveFromRestore = saveFromRestore;
        // Busy from the first moment, so a second click can't start another run while icons load.
        State = InstallState.Running;
        Items.Clear();
        for (var i = 0; i < apps.Count; i++)
            Items.Add(new TransferItemViewModel(apps[i], null, flow) { ShowSeparator = i > 0 });

        await RunAsync(apps, loadIcons: true, generation);
    }

    public void Cancel()
    {
        if (_run is not { IsCancellationRequested: false } run || !IsRunning) return;
        IsStopping = true;
        run.Cancel();
    }

    public void RefreshLocalization()
    {
        OnPropertyChanged((string?)null);
        foreach (var item in Items)
            item.RefreshLocalization();
    }

    /// <summary>Goes back to the sign-in screen; the next Install retries only the unfinished apps.</summary>
    public void PrepareRetryAfterSignIn()
    {
        _retryPending = true;
        State = InstallState.Ready;
    }

    public void Reset()
    {
        ++_runGeneration;
        _retryPending = false;
        _pending = null;
        _resumeDirectory = null;
        _saveFromRestore = false;
        _run?.Cancel();
        Items.Clear();
        State = InstallState.Ready;
        OverallProgress = 0;
        CompletedCount = 0;
        FailedCount = 0;
        WasCanceled = false;
    }

    private async Task RunAsync(IReadOnlyList<InstalledApp> apps, bool loadIcons = false, int generation = 0)
    {
        if (generation != _runGeneration)
            return;

        using var run = new CancellationTokenSource();
        _run = run;
        var flow = Flow;
        var targetUdid = _targetUdid;
        State = InstallState.Running;
        WasCanceled = false;
        var updates = new ConcurrentDictionary<string, TransferUpdate>();
        var active = apps.Select(app => app.PackageKey).ToHashSet(StringComparer.Ordinal);
        foreach (var item in Items.Where(item => active.Contains(item.App.PackageKey)))
            item.Apply(new TransferUpdate(TransferStage.Waiting));
        Recount();

        var useRestoreOptions = flow == Flow.Restore || _saveFromRestore;
        var options = new TransferOptions(
            _resumeDirectory ?? _services.DownloadDirectory,
            _services.Settings.Current.KeepDownloads,
            useRestoreOptions ? VersionPolicy.Latest : _services.Settings.Current.VersionPolicy,
            !useRestoreOptions && _services.Settings.Current.AcquireFreeLicenses,
            TransferOptions.KeyFor(_services.Settings.Current.ActiveAccount));

        AppLog.Info($"{flow}: {apps.Count} app(s).");
        KeepAwake.Enable();
        TransferUpdate? interrupted = null;
        try
        {
            if (loadIcons)
            {
                for (var i = 0; i < apps.Count; i++)
                {
                    run.Token.ThrowIfCancellationRequested();
                    var icon = await _icons.GetAsync(apps[i].BundleId).WaitAsync(run.Token);
                    run.Token.ThrowIfCancellationRequested();
                    if (generation == _runGeneration)
                        Items[i] = new TransferItemViewModel(apps[i], icon, flow) { ShowSeparator = i > 0 };
                }
            }

            run.Token.ThrowIfCancellationRequested();
            if (generation != _runGeneration)
                return;
            var rows = Items.DistinctBy(i => i.App.PackageKey).ToDictionary(i => i.App.PackageKey);
            void ReportCurrent(InstalledApp app, TransferUpdate update)
            {
                if (rows.TryGetValue(app.PackageKey, out var item))
                    Report(item, update, generation, updates);
            }
            switch (flow)
            {
                case Flow.Save:
                    Directory.CreateDirectory(options.DownloadDirectory);
                    if (_pending is { } pending)
                        await _services.Transfers.ResumeAsync(apps.Select(app => pending[app.PackageKey]).ToList(), options, ReportCurrent, run.Token);
                    else
                        await _services.Transfers.SaveAsync(apps, options with { KeepDownloads = true }, ReportCurrent, run.Token);
                    break;
                case Flow.InstallSaved:
                    await _services.Transfers.InstallSavedAsync(apps.Select(a => _saved[a.BundleId]).ToList(), targetUdid!, ReportCurrent, run.Token);
                    break;
                default:
                    await _services.Transfers.RunAsync(apps, targetUdid!, options, ReportCurrent, run.Token);
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            if (generation != _runGeneration)
                return;
            WasCanceled = true;
            interrupted = new TransferUpdate(TransferStage.Canceled);
            AppLog.Info("Installation stopped by the user.");
        }
        catch (Exception ex)
        {
            if (generation != _runGeneration)
                return;
            AppLog.Error("The installation run failed.", ex);
            interrupted = new TransferUpdate(TransferStage.Failed, Failure: TransferFailure.Unknown, Detail: ex.Message);
        }
        finally
        {
            KeepAwake.Disable();
            if (ReferenceEquals(_run, run))
                _run = null;
        }

        if (generation != _runGeneration)
            return;
        // A busy UI queue can outlive the transfer. Reconcile the worker's final states
        // on this continuation before showing the summary, without relying on a delay.
        foreach (var item in Items.Where(item => active.Contains(item.App.PackageKey)))
        {
            if (updates.TryGetValue(item.App.PackageKey, out var latest))
                item.Apply(latest);
            if (interrupted is { } stop && !item.IsCompleted && !item.IsFailed)
                item.Apply(stop);
        }
        Recount();
        State = InstallState.Finished;
        AppLog.Info($"Finished: {CompletedCount} done, {FailedCount} failed.");
    }

    private void Report(TransferItemViewModel item, TransferUpdate update, int generation, ConcurrentDictionary<string, TransferUpdate> updates)
    {
        if (generation != _runGeneration)
            return;

        // Progress arrives very often; only forward visible changes to the UI thread.
        var key = item.App.PackageKey;
        if (updates.TryGetValue(key, out var last) && last.Stage == update.Stage
            && Math.Abs((last.Fraction ?? 0) - (update.Fraction ?? 0)) < 0.005
            && Math.Abs(last.BytesReceived - update.BytesReceived) < 2_000_000)
            return;
        updates[key] = update;

        _dispatcher.TryEnqueue(() =>
        {
            if (generation != _runGeneration || !IsRunning || updates[key] != update)
                return;
            var progress = item.OverallFraction;
            var completed = item.IsCompleted;
            var failed = item.IsFailed;
            item.Apply(update);
            if (item.IsCompleted != completed)
                CompletedCount += item.IsCompleted ? 1 : -1;
            if (item.IsFailed != failed)
                FailedCount += item.IsFailed ? 1 : -1;
            OverallProgress = Math.Clamp(OverallProgress + (item.OverallFraction - progress) * 100 / Items.Count, 0, 100);
        });
    }

    private void Recount()
    {
        CompletedCount = Items.Count(i => i.IsCompleted);
        FailedCount = Items.Count(i => i.IsFailed);
        OverallProgress = Items.Count == 0 ? 0 : Items.Sum(i => i.OverallFraction) / Items.Count * 100;
    }

    private void UpdateSetting(Action<AppSettings> change)
    {
        change(_services.Settings.Current);
        _services.Settings.Save();
        OnPropertyChanged((string?)null);
    }
}
