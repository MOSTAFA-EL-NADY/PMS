namespace PMS.Domain.Enums;

/// <summary>
/// Loyalty tier, worked out from a customer's lifetime points against the tenant's thresholds
/// (<see cref="Entities.LoyaltySettings"/>) — never stored. Sent to the UI as its name
/// (`customers.tier.Bronze` …).
/// </summary>
public enum CustomerTier
{
    Bronze,
    Silver,
    Gold,
    Platinum
}
