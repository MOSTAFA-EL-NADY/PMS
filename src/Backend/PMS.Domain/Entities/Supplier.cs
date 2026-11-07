using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// A vendor the tenant buys stock from. Never hard-deleted — purchase orders point at it — so it
/// is deactivated instead, which keeps it off new purchase orders. All text is user data, any language.
/// </summary>
public class Supplier : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    /// <summary>Unique per tenant, ignoring case.</summary>
    public string Name { get; set; } = string.Empty;
    public string? ContactName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}
