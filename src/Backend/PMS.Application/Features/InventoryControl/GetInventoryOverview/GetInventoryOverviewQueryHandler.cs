using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Features.InventoryControl.Common;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.InventoryControl.GetInventoryOverview;

/// <summary>
/// Every figure is an aggregate in the database (counts, sums, a few top-N lists), so the page
/// never has to load the stock rows to describe them. Statuses follow <see cref="StockStatusCodes"/>.
/// Counted per item at a store over <see cref="StockPositions"/>: an active item never stocked at an
/// active store counts there as out of stock.
/// </summary>
public class GetInventoryOverviewQueryHandler : IRequestHandler<GetInventoryOverviewQuery, InventoryOverviewDto>
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<Store> _stores;
    private readonly IGenericRepository<Category> _categories;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<SalesOrderLine> _saleLines;
    private readonly ICurrentUserPermissions _permissions;

    public GetInventoryOverviewQueryHandler(
        IGenericRepository<InventoryStock> stock, IGenericRepository<Store> stores,
        IGenericRepository<Category> categories, IGenericRepository<ProductVariant> variants,
        IGenericRepository<SalesOrderLine> saleLines, ICurrentUserPermissions permissions)
    {
        _stock = stock; _stores = stores; _categories = categories; _variants = variants;
        _saleLines = saleLines; _permissions = permissions;
    }

    private sealed class Aggregate
    {
        public Guid Key { get; init; }
        public int ItemCount { get; init; }
        public int Units { get; init; }
        public int LowCount { get; init; }
        public int OutCount { get; init; }
        public decimal CostValue { get; init; }
        public decimal RetailValue { get; init; }
    }

    public async Task<InventoryOverviewDto> Handle(GetInventoryOverviewQuery request, CancellationToken ct)
    {
        // Cost and margin go out only with catalog.cost.view (decision 3, docs/rbac-plan.md):
        // without it the whole value block and every breakdown's cost are null.
        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        var storeId = request.StoreId;
        if (storeId is { } id && !await _stores.Query().AnyAsync(s => s.Id == id, ct))
            // The tenant filter hides other tenants' stores, so a foreign id reads as unknown (404).
            throw new NotFoundException(ErrorCodes.Store.NotFound, "Store not found.");

        // Every item at every store in scope, a never-stocked one at zero (out of stock).
        var rows = StockPositions.Query(_stock.Query(), _variants.Query(), _stores.Query(), storeId);
        var inStock = rows.Where(r => r.OnHand > 0);

        var totals = await rows
            .GroupBy(_ => 1)
            .Select(g => new
            {
                ItemCount = g.Select(r => r.VariantId).Distinct().Count(),
                ProductCount = g.Select(r => r.ProductId).Distinct().Count(),
                Units = g.Sum(r => r.OnHand > 0 ? r.OnHand : 0),
                InStock = g.Count(r => r.OnHand > 0 && r.OnHand > r.ReorderPoint),
                Low = g.Count(r => r.OnHand > 0 && r.OnHand <= r.ReorderPoint),
                Out = g.Count(r => r.OnHand <= 0),
                Negative = g.Count(r => r.OnHand < 0),
                CostValue = g.Sum(r => r.OnHand > 0 ? r.OnHand * r.CostPrice : 0m),
                RetailValue = g.Sum(r => r.OnHand > 0 ? r.OnHand * r.SellingPrice : 0m)
            })
            .FirstOrDefaultAsync(ct);

        var since = DateTime.UtcNow.AddDays(-InventoryOverviewRules.SalesWindowDays);
        var soldLines = _saleLines.Query()
            .Where(l => l.Order!.Status != OrderStatus.Voided && l.Order.TransactionDateTime >= since);
        if (storeId is { } window)
            soldLines = soldLines.Where(l => l.Order!.StoreId == window);

        // Slow movers: in stock in scope, and not sold in scope over the window (as the report has it).
        // NOT EXISTS, never NOT IN (see StockValueRows.SlowMovers): NOT IN times out on a busy shop.
        var slow = await inStock
            .Where(r => !soldLines.Any(l => l.VariantId == r.VariantId))
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Select(r => r.VariantId).Distinct().Count(), Cost = g.Sum(r => r.OnHand * r.CostPrice) })
            .FirstOrDefaultAsync(ct);

        var categories = await BreakdownAsync(rows.GroupBy(r => r.CategoryId), ct);
        var categoryIds = categories.Select(c => c.Key).ToList();
        var categoryNames = await _categories.Query()
            .Where(c => categoryIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, ct);

        var stores = new List<InventoryBreakdownDto>();
        if (storeId is null)
        {
            var perStore = await BreakdownAsync(rows.GroupBy(r => r.StoreId), ct);
            var storeNames = await _stores.Query().ToDictionaryAsync(s => s.Id, s => new { s.Name, s.IsActive }, ct);
            // Every active store shows, an empty one at zero; an inactive one only while it holds stock rows.
            stores = storeNames
                .Where(s => s.Value.IsActive || perStore.Any(p => p.Key == s.Key))
                .Select(s => ToBreakdown(perStore.FirstOrDefault(p => p.Key == s.Key) ?? new Aggregate { Key = s.Key }, s.Value.Name, costVisible))
                .OrderByDescending(s => s.RetailValue).ThenBy(s => s.Name, StringComparer.Ordinal)
                .ToList();
        }

        return new InventoryOverviewDto
        {
            ItemCount = totals?.ItemCount ?? 0,
            ProductCount = totals?.ProductCount ?? 0,
            Units = totals?.Units ?? 0,
            InStockCount = totals?.InStock ?? 0,
            LowCount = totals?.Low ?? 0,
            OutCount = totals?.Out ?? 0,
            NegativeCount = totals?.Negative ?? 0,
            SlowMoverCount = slow?.Count ?? 0,
            SalesWindowDays = InventoryOverviewRules.SalesWindowDays,
            Categories = categories
                .Select(c => ToBreakdown(c, categoryNames.GetValueOrDefault(c.Key, string.Empty), costVisible))
                .OrderByDescending(c => c.RetailValue).ThenBy(c => c.Name, StringComparer.Ordinal)
                .ToList(),
            Stores = stores,
            Value = costVisible
                ? await ValueAsync(inStock, totals?.CostValue ?? 0m, totals?.RetailValue ?? 0m, slow?.Cost ?? 0m, ct)
                : null
        };
    }

    private static Task<List<Aggregate>> BreakdownAsync(IQueryable<IGrouping<Guid, StockPosition>> groups, CancellationToken ct)
        => groups.Select(g => new Aggregate
        {
            Key = g.Key,
            ItemCount = g.Select(r => r.VariantId).Distinct().Count(),
            Units = g.Sum(r => r.OnHand > 0 ? r.OnHand : 0),
            LowCount = g.Count(r => r.OnHand > 0 && r.OnHand <= r.ReorderPoint),
            OutCount = g.Count(r => r.OnHand <= 0),
            CostValue = g.Sum(r => r.OnHand > 0 ? r.OnHand * r.CostPrice : 0m),
            RetailValue = g.Sum(r => r.OnHand > 0 ? r.OnHand * r.SellingPrice : 0m)
        }).ToListAsync(ct);

    private static InventoryBreakdownDto ToBreakdown(Aggregate a, string name, bool costVisible) => new()
    {
        Id = a.Key,
        Name = name,
        ItemCount = a.ItemCount,
        Units = a.Units,
        LowCount = a.LowCount,
        OutCount = a.OutCount,
        CostValue = costVisible ? MoneyMath.Round(a.CostValue) : null,
        RetailValue = MoneyMath.Round(a.RetailValue)
    };

    private async Task<InventoryValueSummaryDto> ValueAsync(
        IQueryable<StockPosition> inStock, decimal cost, decimal retail, decimal slowCost, CancellationToken ct)
    {
        var zeroCost = await inStock.Where(r => r.CostPrice <= 0).Select(r => r.VariantId).Distinct().CountAsync(ct);

        var top = await inStock
            .GroupBy(r => r.VariantId)
            .Select(g => new
            {
                VariantId = g.Key,
                OnHand = g.Sum(r => r.OnHand),
                Cost = g.Sum(r => r.OnHand * r.CostPrice),
                Retail = g.Sum(r => r.OnHand * r.SellingPrice)
            })
            .OrderByDescending(x => x.Cost).ThenBy(x => x.VariantId)
            .Take(InventoryOverviewRules.TopListSize)
            .ToListAsync(ct);
        var names = await NamesAsync(top.Select(t => t.VariantId), ct);

        var costValue = MoneyMath.Round(cost);
        var retailValue = MoneyMath.Round(retail);
        var profit = retailValue - costValue;
        return new InventoryValueSummaryDto
        {
            CostValue = costValue,
            RetailValue = retailValue,
            PotentialProfit = profit,
            MarginPercent = ReportMath.MarginPercent(profit, retailValue),
            SlowMoverCostValue = MoneyMath.Round(slowCost),
            ZeroCostCount = zeroCost,
            TopByValue = top.Select(t => new TopValueItemDto
            {
                VariantId = t.VariantId,
                ProductName = names.GetValueOrDefault(t.VariantId)?.ProductName ?? string.Empty,
                Sku = names.GetValueOrDefault(t.VariantId)?.Sku ?? string.Empty,
                OnHand = t.OnHand,
                CostValue = MoneyMath.Round(t.Cost),
                RetailValue = MoneyMath.Round(t.Retail)
            }).ToList()
        };
    }

    private sealed record VariantName(string ProductName, string Sku);

    private async Task<Dictionary<Guid, VariantName>> NamesAsync(IEnumerable<Guid> variantIds, CancellationToken ct)
    {
        var ids = variantIds.Distinct().ToList();
        return await _variants.Query()
            .Where(v => ids.Contains(v.Id))
            .Select(v => new { v.Id, v.Product!.Name, v.Sku })
            .ToDictionaryAsync(v => v.Id, v => new VariantName(v.Name, v.Sku), ct);
    }
}
