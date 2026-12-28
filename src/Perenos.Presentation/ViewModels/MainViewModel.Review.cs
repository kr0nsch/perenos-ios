using Perenos.Core.Devices;
using Perenos.Core.Transfer;
using Perenos.Services;

namespace Perenos.ViewModels;

/// <summary>Safe to display in the selection flyout. No file paths or account identifiers.</summary>
public sealed record ReviewApp(string Name, string Detail)
{
    public override string ToString() => $"{Name}, {Detail}";
}

public sealed partial class MainViewModel
{
    // On returning from sign-in for a retry, Install keeps the previous run's rows
    // and only restarts failed or canceled items. Do not list completed apps again.
    private bool ReviewingRetry => Install.IsReady && Install.Items.Count > 0;
    private bool ReviewingRestore => Flow == Flow.Restore || _restoreAppsToSave is not null;
    private IEnumerable<InstalledApp> RetryAppsForReview => Install.Items
        .Where(item => item.CanRetry)
        .Select(item => item.App);

    private int ReviewCount
    {
        get
        {
            if (!ShowInstallSummary || (ReviewingRestore && _restoreAccountKey != TransferOptions.KeyFor(Account.Email)))
                return 0;
            if (!ReviewingRetry)
                return SelectedCount;

            // The journal is re-filtered on sign-in. Never expose a previous
            // session's retry list if those downloads are no longer available.
            if (_resumeDownloads is not null)
            {
                var pending = _resumeDownloads.Select(entry => entry.ToInstalledApp()).ToHashSet();
                if (!RetryAppsForReview.All(pending.Contains))
                    return 0;
            }
            return Install.RetryableCount;
        }
    }

    public bool CanReviewApps => ReviewCount > 0;
    public string ReviewCountText => Loc.Plural("Apps_Count", ReviewCount);

    public IReadOnlyList<ReviewApp> ReviewApps
    {
        get
        {
            if (!CanReviewApps)
                return [];

            // Saving from Restore switches Flow to Save. Use the actual snapshot
            // passed to the runner, and look up its metadata by store identity.
            var source = ReviewingRestore ? Restore : AppList;
            if (ReviewingRetry || _restoreAppsToSave is not null)
            {
                var metadata = source.SelectedItems.DistinctBy(item => item.App.PackageKey)
                    .ToDictionary(item => item.App.PackageKey);
                var apps = ReviewingRetry ? RetryAppsForReview : _restoreAppsToSave!;
                return apps.Select(app => ReviewRow(app, metadata.GetValueOrDefault(app.PackageKey))).ToList();
            }

            if (_resumeDownloads is not null)
                return _resumeDownloads.Select(entry => ReviewRow(entry.ToInstalledApp(), null)).ToList();

            return source.SelectedItems
                .Where(item => Flow != Flow.InstallSaved || item.Saved is not null)
                .Select(item => ReviewRow(item.App, item)).ToList();
        }
    }

    private ReviewApp ReviewRow(InstalledApp app, AppItemViewModel? item)
    {
        var origin = item?.Restore?.InPurchaseHistory switch
        {
            true => Loc.Get("Review_Purchases"),
            false => Loc.Get("Review_Catalog"),
            _ when _resumeDownloads is not null => Loc.Get("Review_Interrupted"),
            _ when Flow == Flow.InstallSaved => Loc.Get("Start_Later.Title"),
            _ when ReviewingRestore => Loc.Get("Summary_Apps"),
            _ => "iPhone",
        };
        var parts = new List<string> { origin };
        if (item?.RelatedService is { } family)
            parts.Add(family);
        if (app.AppStoreId is > 0)
            parts.Add($"ID {app.AppStoreId}");

        if (_resumeDownloads is not null)
        {
            if (!string.IsNullOrEmpty(app.ExternalVersionId))
                parts.Add(Loc.Format("Review_Build", app.ExternalVersionId));
        }
        else if (Flow == Flow.InstallSaved || (!ReviewingRestore && Install.UseSourceVersion))
        {
            if (!string.IsNullOrWhiteSpace(app.Version) && (Flow == Flow.InstallSaved || !string.IsNullOrEmpty(app.ExternalVersionId)))
                parts.Add(Loc.Format("App_Version", app.Version));
        }
        else if (item?.HasPinned == true && item.PinnedVersionId == app.LatestExternalVersionId)
        {
            parts.Add(item.PinnedText);
        }
        return new ReviewApp(app.Name, string.Join("  ·  ", parts));
    }
}
