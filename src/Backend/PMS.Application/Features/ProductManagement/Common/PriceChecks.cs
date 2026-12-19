namespace PMS.Application.Features.ProductManagement.Common;

/// <summary>The price-check filter values the products list accepts.</summary>
public static class PriceChecks
{
    /// <summary>Only items whose selling price is below their cost (needs <c>catalog.cost.view</c>).</summary>
    public const string BelowCost = "below-cost";

    public static readonly IReadOnlyList<string> All = [BelowCost];
}
