namespace PMS.Application.Features.Purchasing.Common;

/// <summary>Request limits for purchasing.</summary>
public static class PurchaseLimits
{
    /// <summary>Most lines one purchase order may carry.</summary>
    public const int MaxLinesPerOrder = 500;

    /// <summary>Most units of one item a purchase order line may order (or one receipt receive).</summary>
    public const int MaxLineQuantity = 100_000;

    /// <summary>
    /// Most rows one invoice file import may match. The file may hold more rows than an order may
    /// have lines (<see cref="MaxLinesPerOrder"/>): repeated items merge, and the screen refuses to
    /// add more lines than an order takes.
    /// </summary>
    public const int MaxImportRows = 1000;

    /// <summary>
    /// Days past today (UTC) a payment date may be: the user's local "today" can already be
    /// tomorrow in UTC. Anything later is a future date (<c>PURCHASE.PAYMENT_DATE_IN_FUTURE</c>).
    /// </summary>
    public const int PaymentDateSlackDays = 1;
}
