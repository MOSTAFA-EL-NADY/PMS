using Microsoft.EntityFrameworkCore;

namespace PMS.Admin.Application.Common;

/// <summary>
/// The admin works across every shop, so the tenant filter (which, with no tenant, hides every
/// shop's rows) has to be set aside. This is the one place in the admin that does it (the Semgrep
/// rule allows this file by name): every admin query or command that reads a shop's rows starts with
/// <see cref="AcrossTenants{T}"/>, and then narrows to the shop it is about. Only
/// <c>[PlatformAdminOnly]</c> requests reach the handlers that call it (AdminIsolationTests).
/// </summary>
public static class CrossTenantReads
{
    /// <summary>Every shop's rows of <typeparamref name="T"/>: narrow them to one shop straight after.</summary>
    public static IQueryable<T> AcrossTenants<T>(this IQueryable<T> rows) where T : class
        => rows.IgnoreQueryFilters();
}
