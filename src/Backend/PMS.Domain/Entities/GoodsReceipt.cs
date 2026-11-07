using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// One receiving session against a purchase order: what arrived, at what cost, received by whom.
/// Created only by <see cref="PurchaseOrder.Receive"/>. The Guid id may come from the client, so a
/// retried request never receives the same goods twice. Immutable.
/// </summary>
public class GoodsReceipt : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid PurchaseOrderId { get; set; }
    /// <summary>Where the goods went into stock (the order's store).</summary>
    public Guid StoreId { get; set; }
    public Guid UserId { get; set; }
    public DateTime ReceivedAt { get; set; }
    /// <summary>Why the cost differs from the order, or any other remark. User text, any language.</summary>
    public string? Note { get; set; }
    public decimal Total { get; set; }

    public PurchaseOrder? PurchaseOrder { get; set; }
    public Store? Store { get; set; }
    public User? User { get; set; }
    public ICollection<GoodsReceiptLine> Lines { get; set; } = new List<GoodsReceiptLine>();
}
