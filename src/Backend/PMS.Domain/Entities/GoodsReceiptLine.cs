using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>Units of one order line received in one session, at the cost actually paid — the historical cost record.</summary>
public class GoodsReceiptLine : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid GoodsReceiptId { get; set; }
    public Guid PurchaseOrderLineId { get; set; }
    public Guid VariantId { get; set; }
    public int Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineTotal { get; set; }

    public GoodsReceipt? GoodsReceipt { get; set; }
    public PurchaseOrderLine? PurchaseOrderLine { get; set; }
    public ProductVariant? Variant { get; set; }
}
