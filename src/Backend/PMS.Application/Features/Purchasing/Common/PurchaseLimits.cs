namespace PMS.Application.Features.Purchasing.Common;

/// <summary>Request limits for purchasing.</summary>
public static class PurchaseLimits
{
    /// <summary>Most lines one purchase order may carry.</summary>
    public const int MaxLinesPerOrder = 500;

    /// <summary>Most units of one item a purchase order line may order (or one receipt receive).</summary>
    public const int MaxLineQuantity = 100_000;

    /// <summary>
    /// Days past today (UTC) a payment date may be: the user's local "today" can already be
    /// tomorrow in UTC. Anything later is a future date (<c>PURCHASE.PAYMENT_DATE_IN_FUTURE</c>).
    /// </summary>
    public const int PaymentDateSlackDays = 1;
}
