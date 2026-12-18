using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;

namespace PMS.Application.Common.Inventory;

/// <summary>Units coming into stock at a known unit cost (a delivery, or sold units coming back).</summary>
public sealed record CostInflow(Guid VariantId, int Quantity, decimal UnitCost);

/// <summary>
/// Keeps each item's cost price at its moving weighted average (<see cref="WeightedAverageCost"/>):
/// every inflow is blended with what is on hand across ALL stores — the cost is per item, not per
/// store. Used by goods receipts (at the received cost), returns put back into stock and voided
/// sales (both at the cost the units were sold at). Each sale line keeps the cost at the time of
/// sale, so past sales and their profit never change.
/// <para>
/// Must run inside the caller's transaction BEFORE the inflow's stock is posted and saved: the
/// on-hand quantity is read from the database as it stood before the movement. The caller saves.
/// A primary item also carries its new cost to the product's default cost, so the product form
/// shows the cost now in use rather than the one typed when the product was created.
/// </para>
/// </summary>
public sealed class InventoryCostAveraging
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<ProductVariant> _variants;

    public InventoryCostAveraging(IGenericRepository<InventoryStock> stock, IGenericRepository<ProductVariant> variants)
    {
        _stock = stock; _variants = variants;
    }

    public async Task ApplyAsync(IReadOnlyCollection<CostInflow> inflows, CancellationToken ct)
    {
        var incoming = inflows.Where(i => i.Quantity > 0).ToList();
        if (incoming.Count == 0) return;

        var variantIds = incoming.Select(i => i.VariantId).Distinct().ToList();
        var onHand = await _stock.Query()
            .Where(s => variantIds.Contains(s.VariantId))
            .GroupBy(s => s.VariantId)
            .Select(g => new { VariantId = g.Key, Quantity = g.Sum(s => s.QuantityOnHand) })
            .ToDictionaryAsync(x => x.VariantId, x => x.Quantity, ct);
        var variants = await _variants.QueryTracked()
            .Include(v => v.Product)
            .Where(v => variantIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, ct);

        // In order, so two inflows of one item (two lines of one return) each count the other.
        foreach (var inflow in incoming)
        {
            if (!variants.TryGetValue(inflow.VariantId, out var variant)) continue;
            var before = onHand.GetValueOrDefault(inflow.VariantId);
            variant.CostPrice = WeightedAverageCost.Blend(before, variant.CostPrice, inflow.Quantity, inflow.UnitCost);
            if (variant.IsPrimary && variant.Product is { } product) product.BaseCost = variant.CostPrice;
            onHand[inflow.VariantId] = before + inflow.Quantity;
        }
    }
}
