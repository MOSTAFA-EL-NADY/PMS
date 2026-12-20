namespace PMS.Application.Common.Time;

/// <summary>
/// The time zones that decide a calendar day for the current tenant: a branch's own zone, or the
/// tenant's main zone when no branch is named ("all branches", expenses with no branch).
/// The server decides these; nothing a browser sends changes them.
/// </summary>
public interface IBusinessTimeZones
{
    /// <summary>The tenant's main IANA zone.</summary>
    Task<string> TenantAsync(CancellationToken ct);

    /// <summary>The branch's zone; the tenant's main zone for no branch (or one this tenant doesn't have).</summary>
    Task<string> ForStoreAsync(Guid? storeId, CancellationToken ct);
}
