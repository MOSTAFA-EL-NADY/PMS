using PMS.Domain.Common;
using PMS.Domain.Enums;

namespace PMS.Domain.Entities;

/// <summary>One tender against an order (several per order for split payments).</summary>
public class Payment : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid OrderId { get; set; }
    public PaymentMethod Method { get; set; }
    /// <summary>Amount applied to the order.</summary>
    public decimal Amount { get; set; }
    /// <summary>Cash handed over (Amount + change); null for non-cash tenders.</summary>
    public decimal? TenderedAmount { get; set; }
    /// <summary>Gateway / terminal reference for card and wallet payments.</summary>
    public string? Reference { get; set; }
    public DateTime PaidAt { get; set; }
    /// <summary>
    /// Who took the money: the sale's cashier for what was paid at the till, the user who collected it
    /// for the rest of a sale paid in part (<see cref="SalesOrder.CollectBalance"/>). The cashier report
    /// counts each payment for this user. Payments recorded before the column existed got the sale's cashier.
    /// </summary>
    public Guid ReceivedByUserId { get; set; }
    /// <summary>Points redeemed (points tender only).</summary>
    public int? Points { get; set; }
    /// <summary>Money one point was worth at the time (points tender only): <c>Amount = round(Points × PointValue)</c>.</summary>
    public decimal? PointValue { get; set; }

    public SalesOrder? Order { get; set; }
    public User? ReceivedBy { get; set; }
}
