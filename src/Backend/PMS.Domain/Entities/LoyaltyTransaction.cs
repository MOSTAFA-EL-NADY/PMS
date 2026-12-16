using PMS.Domain.Common;
using PMS.Domain.Enums;

namespace PMS.Domain.Entities;

/// <summary>
/// One change to a customer's points — the ledger and the source of truth: a customer's balance
/// is the sum of its entries. Append-only: a mistake is corrected with another entry.
/// </summary>
public class LoyaltyTransaction : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid CustomerId { get; set; }
    public LoyaltyTransactionType Type { get; set; }
    /// <summary>Signed: earned and given-back points are positive, reversals and redeemed points negative, adjustments either.</summary>
    public int Points { get; set; }
    /// <summary>The sale that earned (or, voided, lost) the points.</summary>
    public Guid? SalesOrderId { get; set; }
    /// <summary>The return that took points back.</summary>
    public Guid? SalesReturnId { get; set; }
    /// <summary>Who made the change (the cashier of the sale, or the user who adjusted).</summary>
    public Guid UserId { get; set; }
    /// <summary>Why — required for a manual adjustment. User text, any language.</summary>
    public string? Note { get; set; }

    public Customer? Customer { get; set; }
    public SalesOrder? SalesOrder { get; set; }
    public SalesReturn? SalesReturn { get; set; }
    public User? User { get; set; }

    /// <summary>
    /// Whether the entry counts toward <see cref="Customer.LifetimePoints"/> (and so the tier):
    /// what sales earn and what returns/voids take back do; manual adjustments and spending points
    /// only move the balance.
    /// </summary>
    public static bool CountsTowardTier(LoyaltyTransactionType type)
        => type is LoyaltyTransactionType.Earn or LoyaltyTransactionType.ReturnReversal or LoyaltyTransactionType.VoidReversal;
}
