using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// The code a supplier prints for one of the tenant's items on its invoices, learned when an
/// imported invoice is recorded. Matching an import looks here first, then at barcodes and SKUs.
/// One code names one item per supplier (case ignored); an item may have several codes.
/// The code is user data, any script.
/// </summary>
public class SupplierItemCode : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid SupplierId { get; set; }
    public Guid VariantId { get; set; }
    /// <summary>As printed by the supplier, trimmed.</summary>
    public string Code { get; set; } = string.Empty;

    public Supplier? Supplier { get; set; }
    public ProductVariant? Variant { get; set; }
}
