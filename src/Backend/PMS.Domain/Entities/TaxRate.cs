using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// A tenant-defined tax/VAT rate. <see cref="Name"/> is user data (any language). Checkout applies the
/// tenant's single <see cref="IsDefault"/> rate to every line (prices are tax-exclusive).
/// </summary>
public class TaxRate : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Percentage, e.g. 14 for 14%.</summary>
    public decimal RatePercent { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>At most one per tenant (filtered unique index).</summary>
    public bool IsDefault { get; set; }
}
