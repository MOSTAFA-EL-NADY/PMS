using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// Dimension type scoped to a Category (e.g. Size, Color). Named ProductAttribute to avoid
/// colliding with System.Attribute. Stores a normalized Key plus a display Label.
/// </summary>
public class ProductAttribute : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid CategoryId { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;

    public Category? Category { get; set; }
    public ICollection<ProductAttributeValue> Values { get; set; } = new List<ProductAttributeValue>();
}
