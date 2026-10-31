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

    public SalesOrder? Order { get; set; }
    public ProductVariant? Variant { get; set; }
    public TaxRate? TaxRate { get; set; }
    /// <summary>Units of this line handed back, across every return of the sale.</summary>
    public ICollection<SalesReturnLine> ReturnLines { get; set; } = new List<SalesReturnLine>();
}
