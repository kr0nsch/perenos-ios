namespace Perenos.Core.Ipatool;

public sealed record IpatoolAccount(string Email, string Name);

public sealed record OwnedApp(long AppId, string BundleId, string Name, string Version, DateTimeOffset? PurchaseDate, string? LatestExternalVersionId = null);

/// <summary>One downloadable build of an app, as reported by ipatool get-version-metadata.</summary>
public sealed record AppVersionInfo(
    string ExternalVersionId,
    string? DisplayVersion = null,
    DateTimeOffset? ReleaseDate = null,
    string? MinimumOsVersion = null);

internal sealed record OwnedAppsPage(int Page, int TotalCount, IReadOnlyList<OwnedApp> Apps);

public enum LoginStatus
{
    SignedIn,
    CodeRequired,
    Failed,
}

public sealed record LoginResult(LoginStatus Status, IpatoolAccount? Account = null, string? Error = null);

public enum IpatoolErrorKind
{
    Unknown,
    ToolMissing,
    AccountMismatch,
    NotSignedIn,
    SessionExpired,
    HistoryUnavailable,
    LicenseRequired,
    PaidAppNotSupported,
    SubscriptionRequired,
    TemporarilyUnavailable,
    AppNotFound,
    Network,
    KeychainAccess,
}

public sealed class IpatoolException(IpatoolErrorKind kind, string message) : Exception(message)
{
    public IpatoolErrorKind Kind { get; } = kind;
}

public sealed record DownloadRequest(
    long AppId,
    string BundleId,
    string OutputPath,
    string? ExternalVersionId = null,
    bool AcquireLicense = false);

public enum DownloadPhase
{
    Downloading,
    Finalizing,
}

/// <param name="Fraction">0..1 when the total size is known, otherwise null.</param>
public readonly record struct DownloadProgress(DownloadPhase Phase, double? Fraction, long BytesReceived);
