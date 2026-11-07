using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// One item on a purchase order. Name and SKU are snapshots taken when the line is added.
/// <see cref="UnitCost"/> is the agreed (ordered) cost; what was actually paid per receipt is on
/// <see cref="GoodsReceiptLine.UnitCost"/>.
/// </summary>
public class PurchaseOrderLine : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int QuantityOrdered { get; set; }
    public int QuantityReceived { get; set; }
    public decimal UnitCost { get; set; }

    /// <summary>Units still to come.</summary>
    public int Remaining => QuantityOrdered - QuantityReceived;

    public PurchaseOrder? PurchaseOrder { get; set; }
    public ProductVariant? Variant { get; set; }
}
