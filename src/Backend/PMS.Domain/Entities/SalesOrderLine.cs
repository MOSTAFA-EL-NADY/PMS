using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// One sold variant. Name, SKU and tax rate are SNAPSHOTS taken at sale time, so receipts and
/// history don't change when the product is renamed or the rate is edited later.
/// </summary>
public class SalesOrderLine : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid OrderId { get; set; }
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineDiscount { get; set; }
    public Guid? TaxRateId { get; set; }
    public decimal TaxRatePercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }

    /// <summary>
    /// The variant's cost price when the sale was made (a snapshot, like the name and price), so a
    /// later receipt at another cost does not change past margins.
    /// </summary>
    public decimal UnitCost { get; set; }

    /// <summary>
    /// True for lines sold before costs were recorded: their <see cref="UnitCost"/> was filled
    /// from the cost price at the time of the migration, so reports mark the margin as an estimate.
    /// </summary>
    public bool IsCostEstimated { get; set; }

    public SalesOrder? Order { get; set; }
    public ProductVariant? Variant { get; set; }
    public TaxRate? TaxRate { get; set; }
    /// <summary>Units of this line handed back, across every return of the sale.</summary>
    public ICollection<SalesReturnLine> ReturnLines { get; set; } = new List<SalesReturnLine>();
}
