using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Stats.Common;

namespace PMS.Admin.Application.Features.Tenants.GetTenantStats;

/// <summary>
/// One shop's sales over its last <see cref="Days"/> calendar days (in its main time zone), against
/// the same number of days before: how many sales (voided ones left out), how much in its own
/// currency, the average sale, and a figure per day. Totals only: no customers, items or receipts.
/// </summary>
[PlatformAdminOnly]
public sealed record GetTenantStatsQuery(Guid TenantId, int Days = StatsRules.DefaultDays) : IRequest<TenantStatsDto>;

public sealed record SalesDayDto(DateOnly Date, int Orders, decimal Amount);

public sealed record TenantStatsDto(
    int Days, string TimeZone, string CurrencyCode,
    int Orders, decimal Amount, decimal? AverageSale,
    int OrdersBefore, decimal AmountBefore, decimal? OrdersChangePercent, decimal? AmountChangePercent,
    DateTime? LastSaleAt,
    IReadOnlyList<SalesDayDto> Daily);
