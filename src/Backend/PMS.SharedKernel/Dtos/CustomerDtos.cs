using PMS.SharedKernel.Common;

namespace PMS.SharedKernel.Dtos;

// ---- Customers ----

/// <summary>
/// A customer with their buying activity and points. Name, phone, email and notes are user
/// data, any language; <see cref="Tier"/> is a code (`Bronze`, `Silver`, `Gold`, `Platinum`).
/// </summary>
public class CustomerDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; }
    /// <summary>Current balance; may be negative.</summary>
    public int LoyaltyPoints { get; set; }
    /// <summary>Points earned by sales, net of reversals — what the tier is based on.</summary>
    public int LifetimePoints { get; set; }
    public string Tier { get; set; } = string.Empty;
    /// <summary>Sales rung up for the customer, voided ones left out.</summary>
    public int OrderCount { get; set; }
    /// <summary>What those sales came to, net of refunds.</summary>
    public decimal TotalSpent { get; set; }
    public DateTime? LastPurchaseAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Create or update a customer. <see cref="Name"/> is required, and a phone or an email
/// (<c>CUSTOMER.CONTACT_REQUIRED</c>). <see cref="Id"/> (create only, optional) makes a retried
/// create safe: the same id returns the customer already made.
/// </summary>
public class SaveCustomerRequest
{
    public Guid? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Notes { get; set; }
}

public class SetCustomerActiveRequest
{
    public bool IsActive { get; set; }
}

/// <summary>Headline numbers for the customers screen.</summary>
public class CustomerTotalsDto
{
    public int TotalCustomers { get; set; }
    public int ActiveCustomers { get; set; }
    /// <summary>Active customers per tier code; every tier is present (zeros included).</summary>
    public Dictionary<string, int> ByTier { get; set; } = new();
    /// <summary>Points held by active customers (negative balances count as they are).</summary>
    public long PointsOutstanding { get; set; }
    /// <summary>Average net spend of active customers with at least one sale; 0 when none.</summary>
    public decimal AverageSpend { get; set; }
}

// ---- Loyalty ----

/// <summary>
/// One entry of a customer's points ledger. <see cref="Type"/> is a code
/// (`earn`, `returnReversal`, `voidReversal`, `adjustment`); <see cref="Note"/> is user text.
/// </summary>
public class LoyaltyTransactionDto
{
    public Guid Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public int Points { get; set; }
    public DateTime CreatedAt { get; set; }
    public string User { get; set; } = string.Empty;
    public Guid? OrderId { get; set; }
    /// <summary>Receipt number of the sale, when the entry belongs to one.</summary>
    public string? OrderNumber { get; set; }
    public Guid? ReturnId { get; set; }
    public string? ReturnNumber { get; set; }
    public string? Note { get; set; }
}

/// <summary>
/// A manual points correction: positive adds, negative takes away (the balance may go below
/// zero). <see cref="Note"/> (why) is required. <see cref="Id"/> (optional) makes a retry safe.
/// </summary>
public class AdjustLoyaltyPointsRequest
{
    public Guid? Id { get; set; }
    public int Points { get; set; }
    public string Note { get; set; } = string.Empty;
}

/// <summary>
/// The tenant's loyalty rules. Points are earned on the whole amount paid, tax included:
/// 1 point per <see cref="AmountPerPoint"/>, rounded down. A tier starts at its threshold of
/// lifetime points (below Silver is Bronze).
/// </summary>
public class LoyaltySettingsDto
{
    public bool IsEnabled { get; set; }
    public decimal AmountPerPoint { get; set; }
    public int SilverThreshold { get; set; }
    public int GoldThreshold { get; set; }
    public int PlatinumThreshold { get; set; }
    /// <summary>Whether customers may pay with points (with <see cref="IsEnabled"/>).</summary>
    public bool RedemptionEnabled { get; set; }
    /// <summary>Money one point pays for.</summary>
    public decimal PointValue { get; set; } = LoyaltyDefaults.PointValue;
    /// <summary>Fewest points per sale.</summary>
    public int MinRedeemPoints { get; set; } = LoyaltyDefaults.MinRedeemPoints;
}
