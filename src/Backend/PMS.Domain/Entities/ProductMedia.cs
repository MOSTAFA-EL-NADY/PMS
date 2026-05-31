using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// Image/media for a Product or a specific Variant. Exactly one of ProductId/VariantId is set
/// (enforced via CHECK constraint in EF configuration).
/// </summary>
public class ProductMedia : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid? ProductId { get; set; }
    public Guid? VariantId { get; set; }
    public string Url { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
    public string? MediaType { get; set; }
}
