using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Features.Stats.Common;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Time;
using PMS.Domain.Common;
using PMS.Domain.Entities;

namespace PMS.Admin.Application.Features.Tenants.GetTenantStats;

public sealed class GetTenantStatsQueryHandler : IRequestHandler<GetTenantStatsQuery, TenantStatsDto>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<SalesOrder> _sales;
    private readonly TimeProvider _clock;

    public GetTenantStatsQueryHandler(IGenericRepository<Tenant> tenants, IGenericRepository<SalesOrder> sales, TimeProvider clock)
    {
        _tenants = tenants; _sales = sales; _clock = clock;
    }

    public async Task<TenantStatsDto> Handle(GetTenantStatsQuery request, CancellationToken ct)
    {
        var shop = await _tenants.Query().AcrossTenants().Where(t => t.Id == request.TenantId)
            .Select(t => new { t.TimeZone, t.CurrencyCode }).FirstOrDefaultAsync(ct);
        if (shop is null) await _tenants.Query().EnsureExistsAsync(request.TenantId, ct);
        var zone = string.IsNullOrEmpty(shop!.TimeZone) ? TimeZones.Default : shop.TimeZone;

        var (first, last, from, to) = StatsRules.Window(request.Days, zone, _clock.GetUtcNow().UtcDateTime);
        var beforeFrom = TimeZones.StartOfDayUtc(first.AddDays(-request.Days), zone);
        var sales = _sales.Query().AcrossTenants().Where(o => o.TenantID == request.TenantId);

        var daily = await sales.SoldBetween(from, to)
            .GroupBy(o => ReportDbFunctions.LocalDate(o.TransactionDateTime, zone))
            .Select(g => new { Date = g.Key, Orders = g.Count(), Amount = g.Sum(o => o.TotalAmount) })
            .ToDictionaryAsync(x => x.Date, ct);
        var before = await sales.SoldBetween(beforeFrom, from)
            .GroupBy(o => o.TenantID)
            .Select(g => new { Orders = g.Count(), Amount = g.Sum(o => o.TotalAmount) })
            .FirstOrDefaultAsync(ct);
        var lastSale = await sales.MaxAsync(o => (DateTime?)o.TransactionDateTime, ct);

        var days = new List<SalesDayDto>();
        for (var day = first; day <= last; day = day.AddDays(1))
        {
            var d = daily.GetValueOrDefault(day);
            days.Add(new SalesDayDto(day, d?.Orders ?? 0, d?.Amount ?? 0));
        }
        var orders = days.Sum(d => d.Orders);
        var amount = days.Sum(d => d.Amount);
        int ordersBefore = before?.Orders ?? 0;
        decimal amountBefore = before?.Amount ?? 0;

        return new TenantStatsDto(request.Days, zone, shop.CurrencyCode,
            orders, amount, orders == 0 ? null : Math.Round(amount / orders, DecimalPrecision.MoneyScale, MidpointRounding.AwayFromZero),
            ordersBefore, amountBefore, StatsRules.PercentChange(orders, ordersBefore), StatsRules.PercentChange(amount, amountBefore),
            lastSale, days);
    }
}
