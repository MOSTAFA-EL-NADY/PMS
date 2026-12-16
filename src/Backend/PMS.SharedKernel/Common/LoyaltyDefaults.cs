namespace PMS.SharedKernel.Common;

/// <summary>Points-redemption values a tenant starts with — shared by the entity and the settings DTO.</summary>
public static class LoyaltyDefaults
{
    /// <summary>Money one point pays for.</summary>
    public const decimal PointValue = 0.10m;

    /// <summary>Fewest points that can be spent on one sale.</summary>
    public const int MinRedeemPoints = 100;
}
