using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Common.Tenants;
using PMS.Admin.Application.Features.Stats.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Stats.GetTopTenants;

public sealed class GetTopTenantsQueryHandler : IRequestHandler<GetTopTenantsQuery, PagedResult<TopTenantDto>>
{
    private readonly IGenericRepository<SalesOrder> _sales;
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IPaginator _paginator;
    private readonly TimeProvider _clock;

    public GetTopTenantsQueryHandler(IGenericRepository<SalesOrder> sales, IGenericRepository<Tenant> tenants, IPaginator paginator, TimeProvider clock)
    {
        _sales = sales; _tenants = tenants; _paginator = paginator; _clock = clock;
    }

    public async Task<PagedResult<TopTenantDto>> Handle(GetTopTenantsQuery request, CancellationToken ct)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        // Grouped by the sale's own TenantID (no join to the catalog or the shop inside the group).
        var ordered = _sales.Query().AcrossTenants().SoldBetween(now.AddDays(-request.Days), now)
            .GroupBy(o => o.TenantID)
            .Select(g => new { TenantId = g.Key, Orders = g.Count(), Amount = g.Sum(o => o.TotalAmount) })
            .OrderByDescending(x => x.Orders).ThenByDescending(x => x.Amount).ThenBy(x => x.TenantId);

        return await _paginator.PaginateAsync(ordered, request, async (page, token) =>
        {
            var rows = await page.ToListAsync(token);
            var ids = rows.Select(r => r.TenantId).ToList();
            var shops = await _tenants.Query().AcrossTenants().Where(t => ids.Contains(t.Id))
                .Select(t => new { t.Id, t.Name, t.IsActive, t.CurrencyCode })
                .ToDictionaryAsync(t => t.Id, token);
            return rows.Select(r =>
            {
                var shop = shops[r.TenantId];
                return new TopTenantDto(r.TenantId, shop.Name, TenantStates.Of(shop.IsActive), r.Orders, r.Amount, shop.CurrencyCode);
            }).ToList();
        }, ct);
    }
}
