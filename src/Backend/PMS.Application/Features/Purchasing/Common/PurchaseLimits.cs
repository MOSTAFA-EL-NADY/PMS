namespace PMS.Application.Features.Purchasing.Common;

/// <summary>Request limits for purchasing.</summary>
public static class PurchaseLimits
{
    /// <summary>Most lines one purchase order may carry.</summary>
    public const int MaxLinesPerOrder = 500;

    /// <summary>Most units of one item a purchase order line may order (or one receipt receive).</summary>
    public const int MaxLineQuantity = 100_000;
}
