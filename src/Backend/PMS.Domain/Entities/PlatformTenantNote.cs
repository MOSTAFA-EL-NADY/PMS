using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// A platform admin's note on a shop (<c>PlatformTenantNotes</c>), for the people who run PMS only:
/// the shop never sees it. Not tenant-scoped. Kept, never edited.
/// </summary>
public class PlatformTenantNote : AuditableEntity
{
    public Guid TenantId { get; set; }
    public Guid AdminId { get; set; }
    public string Text { get; set; } = string.Empty;

    public Tenant? Tenant { get; set; }
    public PlatformAdmin? Admin { get; set; }
}
