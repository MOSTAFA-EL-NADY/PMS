using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Stats.Common;

namespace PMS.Admin.Application.Features.Stats.GetOverviewStats;

/// <summary>
/// The home screen's figures, over every shop in the database: shops in each subscription state,
/// sign-ups in the last <c>StatsRules.DefaultDays</c> days against the days before, periods ending
/// within <c>StatsRules.EndingSoonDays</c> days, payments waiting, money confirmed lately and the
/// monthly recurring amount (a yearly price counts a twelfth), active users, and the shops' sales
/// (one row per currency, never added across currencies).
/// </summary>
[PlatformAdminOnly]
public sealed record GetOverviewStatsQuery : IRequest<OverviewStatsDto>;

public sealed record StateCountDto(string State, int Count);

public sealed record OverviewStatsDto(
    int Days,
    IReadOnlyList<StateCountDto> Shops,
    int Signups, int SignupsBefore, decimal? SignupsChangePercent,
    int EndingSoon, int EndingSoonDays,
    int PendingPayments,
    IReadOnlyList<CurrencyAmountDto> Revenue,
    IReadOnlyList<CurrencyAmountDto> MonthlyRecurring,
    int ActiveUsers,
    int SalesCount,
    IReadOnlyList<CurrencySalesDto> Sales);
