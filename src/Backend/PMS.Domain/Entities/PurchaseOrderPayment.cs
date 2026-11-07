using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// Money paid to the supplier against a purchase order. Created only by
/// <see cref="PurchaseOrder.RecordPayment"/>. Never deleted: a payment entered by mistake is
/// <em>removed</em> (<see cref="RemovedAt"/> set), which takes it out of the paid total but keeps
/// it in the history. The Guid id may come from the client, so a retry never pays twice.
/// </summary>
public class PurchaseOrderPayment : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid PurchaseOrderId { get; set; }
    /// <summary>Who recorded it.</summary>
    public Guid UserId { get; set; }
    public decimal Amount { get; set; }
    /// <summary>The day the money was paid (a calendar date, chosen by the user).</summary>
    public DateOnly PaidOn { get; set; }
    /// <summary>User text, any language.</summary>
    public string? Note { get; set; }
    public DateTime? RemovedAt { get; set; }
    public Guid? RemovedByUserId { get; set; }

    public bool IsRemoved => RemovedAt is not null;

    public PurchaseOrder? PurchaseOrder { get; set; }
    public User? User { get; set; }
    public User? RemovedBy { get; set; }
}
