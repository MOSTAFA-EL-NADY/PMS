using MediatR;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Common.Subscriptions;
using PMS.Admin.Application.Common.Tenants;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Application.Common.Identity;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using Microsoft.EntityFrameworkCore;

namespace PMS.Admin.Application.Features.Tenants.GetTenants;

public sealed class GetTenantsQueryHandler : IRequestHandler<GetTenantsQuery, PagedResult<TenantListItemDto>>
{
    internal static readonly SortKeys<Tenant> Sorts = new SortKeys<Tenant>()
        .Add("name", t => t.Name)
        .Add("createdAt", t => t.CreatedAt)
        .Add("endsAt", TenantSubscriptionFilters.EndsAt);

    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<User> _users;
    private readonly TenantFigures _figures;
    private readonly IPaginator _paginator;

    public GetTenantsQueryHandler(IGenericRepository<Tenant> tenants, IGenericRepository<User> users,
        TenantFigures figures, IPaginator paginator)
    {
        _tenants = tenants; _users = users; _figures = figures; _paginator = paginator;
    }

    public async Task<PagedResult<TenantListItemDto>> Handle(GetTenantsQuery request, CancellationToken ct)
    {
        var tenants = _tenants.Query().AcrossTenants();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            var email = UserEmails.Normalize(request.Search);
            var users = _users.Query().AcrossTenants();
            tenants = tenants.Where(t => t.Name.ToLower().Contains(term) || t.Slug.Contains(term)
                                         || users.Any(u => u.TenantID == t.Id && u.Email.Contains(email)));
        }
        if (request.State == TenantStates.Active)
            tenants = tenants.Where(t => t.IsActive);
        else if (request.State == TenantStates.Suspended)
            tenants = tenants.Where(t => !t.IsActive);
        if (!string.IsNullOrEmpty(request.Subscription))
            tenants = tenants.InSubscriptionState(request.Subscription, _figures.Now, await _figures.GraceDaysAsync(ct));

        // Newest shops first unless a column was chosen; the id decides between equal rows.
        var ordered = (Sorts.Order(tenants, request.Sort) ?? tenants.OrderByDescending(t => t.CreatedAt)).ThenBy(t => t.Id);

        return await _paginator.PaginateAsync(ordered, request, async (page, token) =>
        {
            var rows = await page.Select(t => new { t.Id, t.Name, t.Slug, t.IsActive, t.CreatedAt }).ToListAsync(token);
            var figures = await _figures.ForAsync(rows.Select(r => r.Id).ToList(), token);
            var subscriptions = await _figures.SubscriptionsAsync(rows.ToDictionary(r => r.Id, r => r.IsActive), token);
            return rows.Select(r =>
            {
                var f = figures[r.Id];
                var s = subscriptions[r.Id];
                return new TenantListItemDto(r.Id, r.Name, r.Slug, TenantStates.Of(r.IsActive), r.CreatedAt,
                    f.OwnerName, f.OwnerEmail, f.Branches, f.Users, f.Products, f.LastSignInAt,
                    s.State, s.Cycle, s.EndsAt);
            }).ToList();
        }, ct);
    }
}
