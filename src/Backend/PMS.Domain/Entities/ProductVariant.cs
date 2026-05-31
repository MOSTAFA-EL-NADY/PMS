using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// Sellable SKU. SKU and Barcode are unique PER TENANT (composite indexes).
/// CostPrice/SellingPrice are the authoritative pricing source of truth.
/// </summary>
public class ProductVariant : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid ProductId { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public decimal CostPrice { get; set; }
    public decimal SellingPrice { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsActive { get; set; } = true;

    public Product? Product { get; set; }
    public ICollection<VariantAttributeMap> AttributeMap { get; set; } = new List<VariantAttributeMap>();
    public ICollection<InventoryStock> Stocks { get; set; } = new List<InventoryStock>();
}
