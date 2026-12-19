namespace PMS.SharedKernel.Dtos;

/// <summary>
/// What one cashier (or every cashier together) did in a period (decisions: docs/cashier-report-plan.md).
/// A sale counts for the user who rang it up, on its date; a return for the user who took it back, on
/// its date; money for the user who took it, on the day it was taken (the rest of a sale paid in part
/// on the day it was collected). Sales exclude voids; money is tax-exclusive unless it says otherwise.
/// No cost or profit.
/// </summary>
public class CashierFiguresDto
{
    /// <summary>Sales rung up (voids out).</summary>
    public int SaleCount { get; set; }
    /// <summary>Sales after discounts, before tax.</summary>
    public decimal GrossSales { get; set; }
    /// <summary>Everything taken off those sales (promotions and manual discounts).</summary>
    public decimal Discounts { get; set; }
    /// <summary>The part of <see cref="Discounts"/> the cashier gave by hand.</summary>
    public decimal ManualDiscounts { get; set; }
    /// <summary>Gross sales ÷ sale count; 0 without sales.</summary>
    public decimal AverageSale { get; set; }
    /// <summary>Returns the user took back.</summary>
    public int ReturnCount { get; set; }
    /// <summary>What those returns refunded, tax included (cash, card, points and debt taken off).</summary>
    public decimal RefundTotal { get; set; }
    /// <summary>The tax-exclusive share of those returns that comes off sales.</summary>
    public decimal RefundNet { get; set; }
    /// <summary>Gross sales − refund net.</summary>
    public decimal NetSales { get; set; }
    /// <summary>Money taken, by tender (at the till and collected), tax included.</summary>
    public decimal CashReceived { get; set; }
    public decimal CardReceived { get; set; }
    public decimal WalletReceived { get; set; }
    public decimal PointsReceived { get; set; }
    /// <summary>The part of the money taken that was the rest of a sale paid in part.</summary>
    public decimal Collected { get; set; }
    public int CollectionCount { get; set; }
    /// <summary>Cash handed back on returns.</summary>
    public decimal CashRefunded { get; set; }
    /// <summary>Cash that should be in the drawer: cash received − cash refunded.</summary>
    public decimal ExpectedCash { get; set; }
    /// <summary>What customers still owe now on the user's sales of the period.</summary>
    public decimal OutstandingBalance { get; set; }
    public int PartiallyPaidCount { get; set; }
    /// <summary>The user's sales of the period that were voided, and their total (tax included).</summary>
    public int VoidCount { get; set; }
    public decimal VoidTotal { get; set; }
    /// <summary>The user's offline sales of the period still waiting for a manager's review.</summary>
    public int NeedsReviewCount { get; set; }
}

public class CashierReportRowDto : CashierFiguresDto
{
    public Guid UserId { get; set; }
    /// <summary>The user's name, shown as typed.</summary>
    public string Cashier { get; set; } = string.Empty;
}

public class CashierReportTotalsDto : CashierFiguresDto
{
    /// <summary>Users with anything in the period.</summary>
    public int CashierCount { get; set; }
}
