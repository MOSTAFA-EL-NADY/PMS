using PMS.Domain.Common;

namespace PMS.Application.Features.Reporting.Common;

public static class ReportMath
{
    /// <summary>Percent kept for margins (one decimal is what the UI shows; two keep sums honest).</summary>
    public const int PercentScale = 2;

    /// <summary>Gross profit as a percent of net sales; null when there are no net sales to divide by.</summary>
    public static decimal? MarginPercent(decimal grossProfit, decimal netSales)
        => netSales == 0 ? null : Math.Round(grossProfit / netSales * 100m, PercentScale, MidpointRounding.AwayFromZero);

    /// <summary>The same length of time just before [from, to).</summary>
    public static (DateTime From, DateTime To) PreviousPeriod(DateTime from, DateTime to) => (from - (to - from), from);

    /// <summary>Query-string instants arrive as UTC; anything else is treated as UTC rather than local server time.</summary>
    public static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    public static decimal Money(decimal value) => MoneyMath.Round(value);
}
