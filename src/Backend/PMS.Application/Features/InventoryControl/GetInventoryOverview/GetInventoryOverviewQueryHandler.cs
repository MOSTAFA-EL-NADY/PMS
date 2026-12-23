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
    private readonly IGenericRepository<Product> _products;
    private readonly IGenericRepository<SalesOrderLine> _saleLines;
    private readonly ICurrentUserPermissions _permissions;

    public GetInventoryOverviewQueryHandler(
        IGenericRepository<InventoryStock> stock, IGenericRepository<Store> stores,
        IGenericRepository<Category> categories, IGenericRepository<ProductVariant> variants,
        IGenericRepository<SalesOrderLine> saleLines, ICurrentUserPermissions permissions,
        IGenericRepository<Product> products)
    {
        _products = products;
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

        // Every item at every store in scope, a never-stocked one at zero (out of stock), added up per
        // (category, store) without building the item × store pairs (StockPositionStats, B04).
        var cells = await StockPositionStats.CellsAsync(_stock.Query(), _variants.Query(), _products.Query(), _stores.Query(), storeId, ct);
        var counts = await StockPositionStats.CategoriesAsync(_stock.Query(), _variants.Query(), _products.Query(), _stores.Query(), storeId, ct);
        var itemsByCategory = counts.ToDictionary(c => c.CategoryId, c => c.Items);

        // What is on hand is only ever in stock rows: a never-stocked position holds nothing.
        // Joined, not navigated: an aggregate over a navigation inside GroupBy is a subquery per group.
        var inStock =
            from s in StockPositionStats.RowsInScope(_stock.Query(), storeId).Where(s => s.QuantityOnHand > 0)
            join v in _variants.Query() on s.VariantId equals v.Id
            select new OnHandRow
            {
                VariantId = s.VariantId, OnHand = s.QuantityOnHand,
                CostPrice = v.CostPrice, SellingPrice = v.SellingPrice
            };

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

        var categories = cells.GroupBy(c => c.CategoryId)
            .Select(g => Sum(g.Key, g, itemsByCategory.GetValueOrDefault(g.Key)))
            .ToList();
        var categoryIds = categories.Select(c => c.Key).ToList();
        var categoryNames = await _categories.Query()
            .Where(c => categoryIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, ct);

        var stores = new List<InventoryBreakdownDto>();
        if (storeId is null)
        {
            // One position per item at a store, so a store's item count is its positions.
            var perStore = cells.GroupBy(c => c.StoreId).Select(g => Sum(g.Key, g, g.Sum(c => c.Positions))).ToList();
            var storeNames = await _stores.Query().ToDictionaryAsync(s => s.Id, s => new { s.Name, s.IsActive }, ct);
            // Every active store shows, an empty one at zero; an inactive one only while it holds stock rows.
            stores = storeNames
                .Where(s => s.Value.IsActive || perStore.Any(p => p.Key == s.Key))
                .Select(s => ToBreakdown(perStore.FirstOrDefault(p => p.Key == s.Key) ?? new Aggregate { Key = s.Key }, s.Value.Name, costVisible))
                .OrderByDescending(s => s.RetailValue).ThenBy(s => s.Name, StringComparer.Ordinal)
                .ToList();
        }

        var costValue = cells.Sum(c => c.CostValue);
        var retailValue = cells.Sum(c => c.RetailValue);
        return new InventoryOverviewDto
        {
            ItemCount = counts.Sum(c => c.Items),
            ProductCount = counts.Sum(c => c.Products),
            Units = cells.Sum(c => c.Units),
            InStockCount = cells.Sum(c => c.InStock),
            LowCount = cells.Sum(c => c.Low),
            OutCount = cells.Sum(c => c.Out),
            NegativeCount = cells.Sum(c => c.Negative),
            SlowMoverCount = slow?.Count ?? 0,
            SalesWindowDays = InventoryOverviewRules.SalesWindowDays,
            Categories = categories
                .Select(c => ToBreakdown(c, categoryNames.GetValueOrDefault(c.Key, string.Empty), costVisible))
                .OrderByDescending(c => c.RetailValue).ThenBy(c => c.Name, StringComparer.Ordinal)
                .ToList(),
            Stores = stores,
            Value = costVisible
                ? await ValueAsync(inStock, storeId, costValue, retailValue, slow?.Cost ?? 0m, ct)
                : null
        };
    }

    private sealed class OnHandRow
    {
        public Guid VariantId { get; init; }
        public int OnHand { get; init; }
        public decimal CostPrice { get; init; }
        public decimal SellingPrice { get; init; }
    }

    private static Aggregate Sum(Guid key, IEnumerable<StockPositionCell> cells, int itemCount)
    {
        var list = cells.ToList();
        return new Aggregate
        {
            Key = key,
            ItemCount = itemCount,
            Units = list.Sum(c => c.Units),
            LowCount = list.Sum(c => c.Low),
            OutCount = list.Sum(c => c.Out),
            CostValue = list.Sum(c => c.CostValue),
            RetailValue = list.Sum(c => c.RetailValue)
        };
    }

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
        IQueryable<OnHandRow> inStock, Guid? storeId, decimal cost, decimal retail, decimal slowCost, CancellationToken ct)
    {
        var zeroCost = await inStock.Where(r => r.CostPrice <= 0).Select(r => r.VariantId).Distinct().CountAsync(ct);

        // Units per item first (stock rows only), then the item's cost: the cost is one price per item.
        var top = await (
                from u in StockPositionStats.RowsInScope(_stock.Query(), storeId).Where(s => s.QuantityOnHand > 0)
                    .GroupBy(s => s.VariantId)
                    .Select(g => new { VariantId = g.Key, OnHand = g.Sum(s => s.QuantityOnHand) })
                join v in _variants.Query() on u.VariantId equals v.Id
                select new
                {
                    u.VariantId,
                    u.OnHand,
                    Cost = u.OnHand * v.CostPrice,
                    Retail = u.OnHand * v.SellingPrice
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
