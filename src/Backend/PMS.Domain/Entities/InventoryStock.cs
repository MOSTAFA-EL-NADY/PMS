using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// Real-time stock level for a variant at a store. One row per (Tenant, Variant, Store).
/// Uses PostgreSQL xmin as an optimistic-concurrency token (configured in EF).
/// </summary>
public class InventoryStock : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid VariantId { get; set; }
    public Guid StoreId { get; set; }
    public int QuantityOnHand { get; set; }
    public int Reserved { get; set; }
    public int ReorderPoint { get; set; }

    public ProductVariant? Variant { get; set; }
    public Store? Store { get; set; }
}
