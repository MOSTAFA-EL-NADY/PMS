using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// Root multi-tenancy entity. NOT itself ITenantScoped (it is the tenant).
/// Single currency per tenant (CurrencyCode, ISO 4217).
/// </summary>
public class Tenant : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = "USD";
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    /// <summary>
    /// False while PMS has suspended the business (platform admin): nobody signs in, and anyone
    /// signed in is signed out on their next request (AUTH.TENANT_SUSPENDED).
    /// </summary>
    public bool IsActive { get; set; } = true;
    /// <summary>When the business was last suspended (UTC); null while it never was or has been resumed.</summary>
    public DateTime? SuspendedAt { get; set; }
    /// <summary>Why, as a <see cref="Platform.TenantSuspendReasons"/> code; null while not suspended.</summary>
    public string? SuspendReasonCode { get; set; }
    /// <summary>
    /// The business's main IANA time zone (<see cref="TimeZones"/>): new branches start with it, and
    /// it decides the calendar day of "all branches" reports and of anything with no branch.
    /// </summary>
    public string TimeZone { get; set; } = TimeZones.Default;
    /// <summary>
    /// Last purchase order number issued. Incremented atomically (UPDATE … RETURNING) inside the
    /// order's transaction, so PO numbers are sequential per tenant and never repeat.
    /// </summary>
    public long LastPurchaseOrderNumber { get; set; }
    /// <summary>
    /// Last internal barcode sequence issued (see <c>Ean13.Internal</c>), numbered the same way.
    /// A number handed out is never reissued, even if the product it was meant for is never saved.
    /// </summary>
    public long LastInternalBarcodeNumber { get; set; }

    public ICollection<Store> Stores { get; set; } = new List<Store>();
    /// <summary>The shop's subscription (web edition); null on the desktop edition.</summary>
    public TenantSubscription? Subscription { get; set; }
}
