using PMS.Domain.Common;
using PMS.Domain.Enums;

namespace PMS.Domain.Entities;

/// <summary>
/// Units of one sale line handed back. Name and SKU are snapshots, like on the sale line.
/// <see cref="Restock"/> decides whether the units go back into stock (damaged goods may not).
/// </summary>
public class SalesReturnLine : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid ReturnId { get; set; }
    public Guid OriginalLineId { get; set; }
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
    /// <summary>Money refunded for these units, tax included.</summary>
    public decimal RefundAmount { get; set; }
    public ReturnCondition Condition { get; set; }
    public bool Restock { get; set; }

    public SalesReturn? Return { get; set; }
    public SalesOrderLine? OriginalLine { get; set; }
    public ProductVariant? Variant { get; set; }
}
