using PMS.Domain.Common;
using PMS.Domain.Enums;

namespace PMS.Domain.Entities;

/// <summary>
/// Items handed back against a completed sale, and the money refunded for them. Created only by
/// <see cref="SalesOrder.Return"/>, which works out the refund and enforces the return rules.
/// A return is final: there is no approval step. The Guid id may come from the client, so a
/// retried request never refunds twice.
/// </summary>
public class SalesReturn : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid OriginalOrderId { get; set; }
    /// <summary>Where the items came back — and where restocked items go. May differ from the sale's store.</summary>
    public Guid StoreId { get; set; }
    /// <summary>Who processed the return.</summary>
    public Guid UserId { get; set; }
    /// <summary>Sequential per store, like receipt numbers; assigned by the server.</summary>
    public long ReturnNumber { get; set; }
    public DateTime ReturnDateTime { get; set; }
    public ReturnReason Reason { get; set; }
    /// <summary>Optional cashier note. User text, any language.</summary>
    public string? Note { get; set; }
    /// <summary>How the money went back. Recorded only — there is no payment gateway to refund through yet.</summary>
    public PaymentMethod RefundMethod { get; set; }
    public decimal RefundTotal { get; set; }
    /// <summary>Points given back to the customer because part of the sale was paid in points.</summary>
    public int PointsRefunded { get; set; }
    /// <summary>What <see cref="PointsRefunded"/> are worth; the money handed back is <c>RefundTotal − PointsRefundValue</c>.</summary>
    public decimal PointsRefundValue { get; set; }

    public SalesOrder? OriginalOrder { get; set; }
    public Store? Store { get; set; }
    public User? User { get; set; }
    public ICollection<SalesReturnLine> Lines { get; set; } = new List<SalesReturnLine>();
    /// <summary>Loyalty points this return took back from the sale's customer.</summary>
    public ICollection<LoyaltyTransaction> LoyaltyTransactions { get; set; } = new List<LoyaltyTransaction>();
}
