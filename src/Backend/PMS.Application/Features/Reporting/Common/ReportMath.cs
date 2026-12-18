using PMS.Domain.Common;

namespace PMS.Application.Features.Reporting.Common;

public static class ReportMath
{
    /// <summary>
    /// Decimals kept on percentages. The UI rounds again for display (one decimal), so this keeps
    /// enough precision that it is the only rounding that shows: with 2 decimals, 49.545 % became
    /// 49.55 and then "49.6 %" instead of 49.5 %.
    /// </summary>
    public const int PercentScale = 4;

    /// <summary>Gross profit as a percent of net sales; null when there are no net sales to divide by.</summary>
    public static decimal? MarginPercent(decimal grossProfit, decimal netSales)
        => netSales == 0 ? null : Math.Round(grossProfit / netSales * 100m, PercentScale, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Change from <paramref name="previous"/> to <paramref name="current"/> as a percent of the previous
    /// value's size (so a smaller loss reads as a rise); null when there is no previous value to compare.
    /// </summary>
    public static decimal? PercentChange(decimal current, decimal previous)
        => previous == 0 ? null
            : Math.Round((current - previous) / Math.Abs(previous) * 100m, PercentScale, MidpointRounding.AwayFromZero);

    /// <summary><paramref name="part"/> as a percent of <paramref name="whole"/>; 0 when the whole is 0 or less.</summary>
    public static decimal SharePercent(decimal part, decimal whole)
        => whole <= 0 ? 0 : Math.Round(Math.Max(part, 0) / whole * 100m, PercentScale, MidpointRounding.AwayFromZero);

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

    /// <summary>The IANA zone of a request (validated already), or the default.</summary>
    public static TimeZoneInfo Zone(string? timeZone) => TimeZoneInfo.FindSystemTimeZoneById(
        string.IsNullOrWhiteSpace(timeZone) ? ReportLimits.DefaultTimeZone : timeZone.Trim());

    /// <summary>The calendar day of a UTC instant in <paramref name="zone"/>.</summary>
    public static DateOnly LocalDay(DateTime utc, TimeZoneInfo zone) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, zone));

    /// <summary>[from, to) as local days [first, afterLast) — the UI sends local midnights as UTC instants.</summary>
    public static (DateOnly First, DateOnly AfterLast) LocalDays(DateTime from, DateTime to, TimeZoneInfo zone)
        => (LocalDay(from, zone), LocalDay(to, zone));
}
