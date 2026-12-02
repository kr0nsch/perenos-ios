using System.Text.Json;
using Perenos.Core.Catalog;
using Perenos.Core.Devices;
using Perenos.Core.Ipatool;

namespace Perenos.Core.Storefront;

public sealed record RestorableApp(
    OwnedApp Owned,
    InstalledApp? Installed,
    bool IsUnavailableInRussia,
    bool InPurchaseHistory = true,
    RussianServiceApp? CatalogEntry = null)
{
    public string? ServiceFamily => CatalogEntry?.Family;
    public string? ServiceAlias => CatalogEntry?.Alias;

    public InstalledApp ToInstalledApp()
    {
        var catalogVersionMatches = CatalogEntry?.Version is { Length: > 0 } version && version == Owned.Version;
        var app = Installed ?? new InstalledApp(
            Owned.BundleId, Owned.Name, Owned.Version, CatalogEntry?.Developer, Owned.AppId, null, null,
            catalogVersionMatches ? CatalogEntry?.MinimumOsVersion : null,
            catalogVersionMatches ? CatalogEntry?.SizeBytes : null);
        return app with { LatestExternalVersionId = Owned.LatestExternalVersionId ?? app.LatestExternalVersionId };
    }
}

/// <summary>Lists all owned iPhone apps, marks storefront availability and adds optional service candidates.</summary>
public sealed class RestorableAppScanner(
    IAppStoreClient appStore,
    IStorefrontCatalog catalog,
    IReadOnlyList<RussianServiceApp>? russianServices = null,
    RussianServiceCatalog? liveServices = null)
{
    /// <summary>All downloadable builds of an app, oldest first (delegates to the App Store client).</summary>
    public Task<IReadOnlyList<string>> GetVersionsAsync(long appId, CancellationToken cancellationToken = default) =>
        appStore.GetVersionsAsync(appId, cancellationToken);

    /// <summary>Display version, release date and minimum iOS of one build without downloading it.</summary>
    public Task<AppVersionInfo> GetVersionMetadataAsync(long appId, string externalVersionId, CancellationToken cancellationToken = default) =>
        appStore.GetVersionMetadataAsync(appId, externalVersionId, cancellationToken);

    public async Task<IReadOnlyList<RestorableApp>> ScanAsync(
        IReadOnlyList<InstalledApp> installedApps, string storefront = "ru", CancellationToken cancellationToken = default)
    {
        var owned = (await appStore.GetOwnedAppsAsync(cancellationToken).ConfigureAwait(false))
            .Where(app => app.AppId > 0)
            .GroupBy(app => app.AppId)
            .Select(group => group.First())
            .ToList();
        var listingTask = GetListedAppsAsync(owned, storefront, cancellationToken);
        var servicesTask = liveServices?.GetAppsAsync(cancellationToken) ?? Task.FromResult(russianServices ?? []);
        await Task.WhenAll(listingTask, servicesTask).ConfigureAwait(false);
        var listed = await listingTask.ConfigureAwait(false);
        var installedById = installedApps.Where(app => app.AppStoreId is > 0)
            .GroupBy(app => app.AppStoreId!.Value)
            .ToDictionary(group => group.Key, group => group.First());
        var installedByBundle = installedApps.GroupBy(app => app.BundleId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var services = (await servicesTask.ConfigureAwait(false)).Where(app => app.AppId > 0)
            .GroupBy(app => app.AppId)
            .ToDictionary(group => group.Key, group => group.First());
        if (listed is null && services.Values.All(app => app.ListedInRussia))
            throw new HttpRequestException("Could not check the App Store storefront and there are no cached unavailable apps.");
        var ownedIds = owned.Select(app => app.AppId).ToHashSet();

        var result = owned.Select(app =>
        {
            var service = services.GetValueOrDefault(app.AppId);
            return new RestorableApp(
                app,
                installedById.TryGetValue(app.AppId, out var installed) ? installed : installedByBundle.GetValueOrDefault(app.BundleId),
                listed is null
                    ? storefront.Equals("ru", StringComparison.OrdinalIgnoreCase) && service is { ListedInRussia: false }
                    : !listed.Contains(app.AppId),
                CatalogEntry: service);
        }).ToList();

        result.AddRange(services.Values.Where(service => !ownedIds.Contains(service.AppId)).Select(service => new RestorableApp(
            new OwnedApp(service.AppId, service.BundleId, service.Name, service.Version ?? "", null, service.ExternalVersionId),
            installedById.TryGetValue(service.AppId, out var installed) ? installed : installedByBundle.GetValueOrDefault(service.BundleId),
            IsUnavailableInRussia: !service.ListedInRussia,
            InPurchaseHistory: false,
            CatalogEntry: service)));
        return result;
    }

    private async Task<IReadOnlySet<long>?> GetListedAppsAsync(
        IReadOnlyList<OwnedApp> owned, string storefront, CancellationToken cancellationToken)
    {
        if (owned.Count == 0)
            return new HashSet<long>();

        try
        {
            return await catalog.GetAvailableAppIdsAsync(owned.Select(app => app.AppId), storefront, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or InvalidDataException or OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AppLog.Warn("Could not check storefront availability for purchased apps.", ex);
            return null;
        }
    }
}
