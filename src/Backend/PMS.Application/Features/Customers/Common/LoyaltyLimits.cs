namespace PMS.Application.Features.Customers.Common;

/// <summary>Upper bounds of the loyalty numbers users type in.</summary>
public static class LoyaltyLimits
{
    /// <summary>Largest manual adjustment, either way.</summary>
    public const int MaxAdjustmentPoints = 1_000_000;

    /// <summary>Largest money-per-point rate.</summary>
    public const decimal MaxAmountPerPoint = 1_000_000m;

    /// <summary>Largest tier threshold.</summary>
    public const int MaxTierThreshold = 100_000_000;

    /// <summary>Largest money value of one point.</summary>
    public const decimal MaxPointValue = 1_000_000m;

    /// <summary>Largest "fewest points per sale".</summary>
    public const int MaxMinRedeemPoints = 1_000_000;
}
