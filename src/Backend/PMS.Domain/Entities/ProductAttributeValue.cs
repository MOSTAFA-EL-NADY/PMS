using PMS.Domain.Common;

namespace PMS.Domain.Entities;

public class ProductAttributeValue : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid AttributeId { get; set; }
    public string ValueName { get; set; } = string.Empty;
    public int SortOrder { get; set; }

    public ProductAttribute? Attribute { get; set; }
}
