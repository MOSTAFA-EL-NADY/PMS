using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Pricing;

namespace PMS.Application.Common.Pricing;

public static class RunningPromotions
{
    /// <summary>The tenant's promotions running at <paramref name="at"/>, in a stable order (the engine's tie-break).</summary>
    public static async Task<List<PricingPromotion>> RunningAtAsync(
        this IGenericRepository<Promotion> promotions, DateTime at, CancellationToken ct)
    {
        var rows = await promotions.Query()
            .Where(p => p.IsActive && p.StartsAt <= at && (p.EndsAt == null || at < p.EndsAt))
            .OrderBy(p => p.Id)
            .Select(p => new
            {
                p.Id, p.Name, p.Type, p.Value, p.BuyQuantity, p.GetQuantity, p.Scope,
                Categories = p.Targets.Where(t => t.CategoryId != null).Select(t => t.CategoryId!.Value).ToList(),
                Products = p.Targets.Where(t => t.ProductId != null).Select(t => t.ProductId!.Value).ToList()
            })
            .ToListAsync(ct);

        return rows.Select(p => new PricingPromotion(p.Id, p.Name, p.Type, p.Value, p.BuyQuantity, p.GetQuantity,
            p.Scope, p.Categories.ToHashSet(), p.Products.ToHashSet())).ToList();
    }
}
