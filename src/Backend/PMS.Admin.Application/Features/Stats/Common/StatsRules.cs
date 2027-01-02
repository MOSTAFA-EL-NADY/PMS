using FluentValidation;
using PMS.Domain.Enums;
using PMS.Domain.Entities;

namespace PMS.Admin.Application.Features.Stats.Common;

/// <summary>The windows and limits of the panel's statistics. Every figure is worked out in the database over every row.</summary>
public static class StatsRules
{
    /// <summary>The window of the home screen's figures and of a shop's sales, in days.</summary>
    public const int DefaultDays = 30;
    public const int MinDays = 7;
    public const int MaxDays = 365;
    /// <summary>A trial or paid period ending within this many days counts as "ending soon".</summary>
    public const int EndingSoonDays = 7;
    /// <summary>The home screen's most active shops, a page at a time.</summary>
    public const int TopTenantsPageSize = 10;
    /// <summary>The zone the platform's own days (sign-ups) are counted in: PMS is run from Egypt.</summary>
    public const string PlatformTimeZone = PMS.Domain.Common.TimeZones.Default;

    /// <summary>
    /// The last <paramref name="days"/> calendar days in <paramref name="zone"/>, today included: the
    /// first and last day, and the instants the window starts and ends (UTC).
    /// </summary>
    public static (DateOnly First, DateOnly Last, DateTime From, DateTime To) Window(int days, string zone, DateTime nowUtc)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, PMS.Domain.Common.TimeZones.Find(zone)));
        var first = today.AddDays(1 - days);
        return (first, today, PMS.Domain.Common.TimeZones.StartOfDayUtc(first, zone), PMS.Domain.Common.TimeZones.StartOfDayUtc(today.AddDays(1), zone));
    }

    /// <summary>Decimals kept on a percent change (the panel rounds for display).</summary>
    public const int PercentScale = 4;

    /// <summary>(now − previous) as a percent of previous; null when previous is 0.</summary>
    public static decimal? PercentChange(decimal current, decimal previous)
        => previous == 0 ? null : Math.Round((current - previous) / Math.Abs(previous) * 100m, PercentScale, MidpointRounding.AwayFromZero);

    /// <summary>Sales made in [from, to): every status but Voided (as the shop's own reports count them).</summary>
    public static IQueryable<SalesOrder> SoldBetween(this IQueryable<SalesOrder> orders, DateTime from, DateTime to)
        => orders.Where(o => o.Status != OrderStatus.Voided && o.TransactionDateTime >= from && o.TransactionDateTime < to);

    /// <summary>The window's length: <see cref="MinDays"/> to <see cref="MaxDays"/>.</summary>
    public static IRuleBuilderOptions<T, int> ValidDays<T>(this IRuleBuilder<T, int> rule)
        => rule.InclusiveBetween(MinDays, MaxDays);
}

/// <summary>A money figure in one currency: platform totals are never added across currencies.</summary>
public sealed record CurrencyAmountDto(string CurrencyCode, decimal Amount);

/// <summary>Sales in one currency: how many and how much.</summary>
public sealed record CurrencySalesDto(string CurrencyCode, int Orders, decimal Amount);
