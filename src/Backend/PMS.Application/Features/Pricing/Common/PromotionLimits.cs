namespace PMS.Application.Features.Pricing.Common;

public static class PromotionLimits
{
    /// <summary>Most categories or products one promotion can list.</summary>
    public const int MaxTargets = 500;

    /// <summary>Highest percentage a promotion can take off.</summary>
    public const decimal MaxPercent = 100m;

    /// <summary>Largest Buy or Get quantity in a Buy-X-get-Y promotion.</summary>
    public const int MaxBuyGetQuantity = 100;
}
