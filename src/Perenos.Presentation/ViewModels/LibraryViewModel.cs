using CommunityToolkit.Mvvm.ComponentModel;
using Perenos.Core;
using Perenos.Core.Library;
using Perenos.Demo;
using Perenos.Services;

namespace Perenos.ViewModels;

/// <summary>The apps saved on this PC, rescanned whenever a screen needs them.</summary>
public sealed partial class LibraryViewModel(AppServices services) : ObservableObject
{
    private CancellationTokenSource? _scan;
    private string? _actionError;
    private bool _readFailed;

    public bool HasFolderError => _actionError is not null || _readFailed;
    public string FolderError => HasFolderError ? Loc.Get(_actionError ?? "Folder_ReadFailed") : "";

    internal void SetActionError(string? key)
    {
        _actionError = key;
        OnPropertyChanged(nameof(HasFolderError));
        OnPropertyChanged(nameof(FolderError));
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Count), nameof(HasApps), nameof(TotalBytes))]
    public partial LibraryScan Scan { get; private set; } = LibraryScan.Empty;

    [ObservableProperty]
    public partial bool FolderExists { get; private set; }

    public string Folder => services.DownloadDirectory;

    public void RefreshLocalization() => OnPropertyChanged((string?)null);

    public int Count => Scan.Apps.Count;

    public bool HasApps => Count > 0;

    public long TotalBytes => Scan.TotalBytes;

    /// <summary>"Downloads › Perenos" for the default folder, the full path otherwise.</summary>
    public string FolderDisplay
    {
        get
        {
            var folder = Path.TrimEndingDirectorySeparator(Folder);
            var defaultFolder = Path.TrimEndingDirectorySeparator(services.Paths.DefaultDownloadDirectory);
            return services.IsDemo || string.Equals(folder, defaultFolder, StringComparison.OrdinalIgnoreCase)
                ? $"{Loc.Get("Folder_Downloads")} › {(services.IsDemo ? "Perenos" : Path.GetFileName(folder))}"
                : folder;
        }
    }

    public string FolderName => services.IsDemo ? "Perenos" : Path.GetFileName(Path.TrimEndingDirectorySeparator(Folder)) is { Length: > 0 } name ? name : Folder;

    public async Task RefreshAsync()
    {
        _scan?.Cancel();
        using var request = new CancellationTokenSource();
        _scan = request;
        var token = request.Token;
        var folder = Folder;
        var language = Loc.CultureName;
        try
        {
            // Directory.Exists can stall on an offline network folder, so it runs in the background too.
            var (scan, exists) = await Task.Run(() => (SavedAppLibrary.Scan(folder, language, token), Directory.Exists(folder)), token);
            token.ThrowIfCancellationRequested();
            if (services.IsDemo)
                scan = DemoBackend.WithRealisticSizes(scan);
            _readFailed = false;
            Scan = scan;
            FolderExists = exists;
            OnPropertyChanged(nameof(Folder));
            OnPropertyChanged(nameof(FolderDisplay));
            OnPropertyChanged(nameof(FolderName));
            AppLog.Info($"Saved apps: {scan.Apps.Count} ({scan.UnreadableFiles.Count} unreadable, {scan.OlderCopies} older copies).");
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _readFailed = true;
            AppLog.Warn($"Could not read the saved apps folder ({ex.GetType().Name}).");
            Scan = LibraryScan.Empty;
            FolderExists = false;
        }
        finally
        {
            if (ReferenceEquals(_scan, request))
            {
                _scan = null;
                OnPropertyChanged(nameof(HasFolderError));
                OnPropertyChanged(nameof(FolderError));
            }
        }
    }

    public void ChangeFolder(string folder)
    {
        SetActionError(null);
        services.Settings.Current.DownloadDirectory = folder;
        services.Settings.Save();
        AppLog.Info("Download folder changed.");
    }

    public async Task OpenFolderAsync()
    {
        var folder = Folder;
        SetActionError(null);
        try
        {
            // Creating a directory on a removable or network drive can block the UI.
            await Task.Run(() => Directory.CreateDirectory(folder));
            if (Folder != folder)
                return;
            FolderExists = true;
            if (Shell.Open(folder))
                return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            AppLog.Warn($"Could not create the saved apps folder ({ex.GetType().Name}).");
        }
        if (Folder == folder)
            SetActionError("Folder_OpenFailed");
    }
}
