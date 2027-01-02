using PMS.SharedKernel.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Subscriptions;
using PMS.Domain.Entities;

namespace PMS.Admin.Application.Features.Plans.GetPlans;

public sealed class GetPlansQueryHandler : IRequestHandler<GetPlansQuery, PagedResult<PlanDto>>
{
    private readonly IGenericRepository<Plan> _plans;
    private readonly IGenericRepository<TenantSubscription> _subscriptions;
    private readonly IPaginator _paginator;

    public GetPlansQueryHandler(IGenericRepository<Plan> plans, IGenericRepository<TenantSubscription> subscriptions, IPaginator paginator)
    {
        _plans = plans; _subscriptions = subscriptions; _paginator = paginator;
    }

    public async Task<PagedResult<PlanDto>> Handle(GetPlansQuery request, CancellationToken ct)
    {
        var ordered = _plans.Query().OrderBy(p => p.SortOrder).ThenBy(p => p.Id);
        return await _paginator.PaginateAsync(ordered, request, async (page, token) =>
        {
            var rows = await page.ToListAsync(token);
            var ids = rows.Select(r => r.Id).ToList();
            var shops = await _subscriptions.Query().AcrossTenants()
                .Where(s => ids.Contains(s.PlanId))
                .GroupBy(s => s.PlanId)
                .Select(g => new { PlanId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.PlanId, x => x.Count, token);
            return rows.Select(p => new PlanDto(p.Id, p.Code, p.NameAr, p.NameEn, p.PriceMonthly, p.PriceYearly, p.CurrencyCode,
                p.IsPublic, p.IsActive, p.SortOrder, shops.GetValueOrDefault(p.Id),
                SubscriptionStatusBuilder.YearlySavingPercent(p.PriceMonthly, p.PriceYearly))).ToList();
        }, ct);
    }
}
