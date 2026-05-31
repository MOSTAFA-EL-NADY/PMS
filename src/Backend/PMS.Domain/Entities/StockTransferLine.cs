using PMS.Domain.Common;

namespace PMS.Domain.Entities;

public class StockTransferLine : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid TransferId { get; set; }
    public Guid VariantId { get; set; }
    public int QuantityRequested { get; set; }
    public int QuantityReceived { get; set; }

    public StockTransfer? Transfer { get; set; }
    public ProductVariant? Variant { get; set; }
}
