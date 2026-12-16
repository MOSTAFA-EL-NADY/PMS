namespace PMS.Domain.Enums;

/// <summary>
/// Why a customer's points changed. Sent to the UI as a camelCase code (`loyalty.type.*`).
/// Append new values to keep stored ints stable.
/// </summary>
public enum LoyaltyTransactionType
{
    /// <summary>Points earned by a sale (positive).</summary>
    Earn,
    /// <summary>Points taken back because items of the sale were returned (negative).</summary>
    ReturnReversal,
    /// <summary>Points taken back because the sale was voided (negative).</summary>
    VoidReversal,
    /// <summary>A manual correction by a user, with a reason (either sign).</summary>
    Adjustment,
    /// <summary>Points spent paying for a sale (negative).</summary>
    Redeem,
    /// <summary>Spent points given back because the sale was voided or items returned (positive).</summary>
    RedeemReversal
}
