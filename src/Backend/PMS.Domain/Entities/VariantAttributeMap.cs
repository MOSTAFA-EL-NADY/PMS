using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// Links a variant to its specific attribute values (composite PK VariantId + ValueId).
/// </summary>
public class VariantAttributeMap : ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid VariantId { get; set; }
    public Guid ValueId { get; set; }

    public ProductVariant? Variant { get; set; }
    public ProductAttributeValue? Value { get; set; }
}
