using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Common.Subscriptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Security;

namespace PMS.Admin.Application.Features.Tenants.Common;

/// <summary>
/// The figures shown next to a shop, worked out in the database for a handful of shops at a time
/// (a page of the list, or one shop): each figure is one grouped query over that table, by
/// <c>TenantID</c>, never a count per shop.
/// </summary>
public sealed class TenantFigures
{
    private readonly IGenericRepository<Store> _stores;
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<Product> _products;
    private readonly IGenericRepository<SalesOrder> _sales;
    private readonly IGenericRepository<TenantSubscription> _subscriptions;
    private readonly IGenericRepository<PlatformSettings> _settings;
    private readonly TimeProvider _clock;

    public TenantFigures(IGenericRepository<Store> stores, IGenericRepository<User> users,
        IGenericRepository<Product> products, IGenericRepository<SalesOrder> sales,
        IGenericRepository<TenantSubscription> subscriptions, IGenericRepository<PlatformSettings> settings, TimeProvider clock)
    {
        _stores = stores; _users = users; _products = products; _sales = sales;
        _subscriptions = subscriptions; _settings = settings; _clock = clock;
    }

    /// <summary>The platform's grace days.</summary>
    public Task<int> GraceDaysAsync(CancellationToken ct) => _settings.Query().GraceDaysAsync(ct);

    /// <summary>Now, by the admin API's clock.</summary>
    public DateTime Now => _clock.GetUtcNow().UtcDateTime;

    /// <summary>The subscriptions of these shops (<paramref name="tenantActive"/>: whether each is switched on), by tenant.</summary>
    public async Task<IReadOnlyDictionary<Guid, TenantSubscriptionDto>> SubscriptionsAsync(
        IReadOnlyDictionary<Guid, bool> tenantActive, CancellationToken ct)
    {
        if (tenantActive.Count == 0) return new Dictionary<Guid, TenantSubscriptionDto>();
        var grace = await GraceDaysAsync(ct);
        var found = await _subscriptions.Query().ForAsync(tenantActive.Keys.ToList(), tenantActive, grace, Now, ct);
        return tenantActive.ToDictionary(t => t.Key, t => found.GetValueOrDefault(t.Key) ?? SubscriptionReads.None(t.Value));
    }

    public sealed record Figures(int Branches, int Users, int ActiveUsers, int Products, DateTime? LastSignInAt,
        string? OwnerName, string? OwnerEmail);

    public async Task<IReadOnlyDictionary<Guid, Figures>> ForAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken ct)
    {
        if (tenantIds.Count == 0) return new Dictionary<Guid, Figures>();

        var branches = await _stores.Query().AcrossTenants()
            .Where(s => tenantIds.Contains(s.TenantID))
            .GroupBy(s => s.TenantID)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TenantId, x => x.Count, ct);

        var users = await _users.Query().AcrossTenants()
            .Where(u => tenantIds.Contains(u.TenantID))
            .GroupBy(u => u.TenantID)
            .Select(g => new
            {
                TenantId = g.Key,
                Count = g.Count(),
                Active = g.Count(u => u.IsActive),
                LastSignIn = g.Max(u => u.LastLoginAt),
            })
            .ToDictionaryAsync(x => x.TenantId, ct);

        var products = await _products.Query().AcrossTenants()
            .Where(p => tenantIds.Contains(p.TenantID))
            .GroupBy(p => p.TenantID)
            .Select(g => new { TenantId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TenantId, x => x.Count, ct);

        // The owner: the shop's first Admin (the one registration made), joined, not navigated, in the filter.
        var owners = await (
                from u in _users.Query().AcrossTenants()
                where tenantIds.Contains(u.TenantID) && u.Role!.Code == RoleCodes.Admin
                orderby u.TenantID, u.CreatedAt, u.Id
                select new { u.TenantID, u.Username, u.Email })
            .ToListAsync(ct);
        var ownerByTenant = owners.GroupBy(o => o.TenantID).ToDictionary(g => g.Key, g => g.First());

        return tenantIds.ToDictionary(id => id, id =>
        {
            users.TryGetValue(id, out var u);
            ownerByTenant.TryGetValue(id, out var owner);
            return new Figures(branches.GetValueOrDefault(id), u?.Count ?? 0, u?.Active ?? 0,
                products.GetValueOrDefault(id), u?.LastSignIn, owner?.Username, owner?.Email);
        });
    }

    /// <summary>When the shop last sold something (its newest sale), or null.</summary>
    public Task<DateTime?> LastSaleAtAsync(Guid tenantId, CancellationToken ct)
        => _sales.Query().AcrossTenants()
            .Where(o => o.TenantID == tenantId)
            .MaxAsync(o => (DateTime?)o.TransactionDateTime, ct);
}
