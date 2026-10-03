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

    public SalesOrder? Order { get; set; }
}
