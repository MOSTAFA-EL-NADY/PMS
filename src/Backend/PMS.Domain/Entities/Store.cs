using PMS.Domain.Common;

namespace PMS.Domain.Entities;

public class Store : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsWarehouse { get; set; }
    /// <summary>
    /// IANA time zone of the branch (<see cref="TimeZones"/>). Decides the branch's calendar day:
    /// report days, "today" for its expenses and supplier payments, and the time on its receipts.
    /// </summary>
    public string TimeZone { get; set; } = TimeZones.Default;
    /// <summary>
    /// Last receipt number issued at this store. Incremented atomically (UPDATE … RETURNING) inside
    /// the sale's transaction, so numbers are sequential per store and never repeat.
    /// </summary>
    public long LastReceiptNumber { get; set; }
    /// <summary>Last return number issued at this store — numbered the same way as receipts.</summary>
    public long LastReturnNumber { get; set; }

    public Tenant? Tenant { get; set; }
}
