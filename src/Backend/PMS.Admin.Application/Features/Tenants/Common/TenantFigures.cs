using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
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

    public TenantFigures(IGenericRepository<Store> stores, IGenericRepository<User> users,
        IGenericRepository<Product> products, IGenericRepository<SalesOrder> sales)
    {
        _stores = stores; _users = users; _products = products; _sales = sales;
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
