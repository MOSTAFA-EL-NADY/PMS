using PMS.Domain.Common;

namespace PMS.Domain.Entities;

public class Category : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid? ParentCategoryId { get; set; }

    public Category? ParentCategory { get; set; }
    public ICollection<ProductAttribute> Attributes { get; set; } = new List<ProductAttribute>();
    public ICollection<Product> Products { get; set; } = new List<Product>();
}
