using PMS.Domain.Common;
using PMS.Domain.Enums;

namespace PMS.Domain.Entities;

/// <summary>
/// Base product. BaseCost/BasePrice are defaults; the variant value is authoritative when set.
/// </summary>
public class Product : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal BaseCost { get; set; }
    public decimal BasePrice { get; set; }
    public Guid CategoryId { get; set; }
    public ProductStatus Status { get; set; } = ProductStatus.Active;
    public bool IsActive { get; set; } = true;

    public Category? Category { get; set; }
    public ICollection<ProductVariant> Variants { get; set; } = new List<ProductVariant>();
    public ICollection<ProductMedia> Media { get; set; } = new List<ProductMedia>();
}
