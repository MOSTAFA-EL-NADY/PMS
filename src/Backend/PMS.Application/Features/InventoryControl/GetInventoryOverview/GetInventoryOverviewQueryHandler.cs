using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.InventoryControl.Common;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.GetInventoryOverview;

/// <summary>
/// Every figure is an aggregate in the database (counts, sums, a few top-N lists), so the page
/// never has to load the stock rows to describe them. Statuses follow <see cref="StockStatusCodes"/>.
/// </summary>
public class GetInventoryOverviewQueryHandler : IRequestHandler<GetInventoryOverviewQuery, InventoryOverviewDto>
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<Store> _stores;
    private readonly IGenericRepository<Category> _categories;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<SalesOrderLine> _saleLines;
    private readonly IGenericRepository<SalesReturnLine> _returnLines;

    public GetInventoryOverviewQueryHandler(
        IGenericRepository<InventoryStock> stock, IGenericRepository<Store> stores,
        IGenericRepository<Category> categories, IGenericRepository<ProductVariant> variants,
        IGenericRepository<SalesOrderLine> saleLines, IGenericRepository<SalesReturnLine> returnLines)
    {
        _stock = stock; _stores = stores; _categories = categories; _variants = variants;
        _saleLines = saleLines; _returnLines = returnLines;
    }

    /// <summary>
    /// Whether the cost-based figures go out. Always true until permissions exist; then it becomes
    /// the <c>catalog.cost.view</c> check (docs/rbac-plan.md), and every cost figure turns null.
    /// </summary>
    private static bool CostVisible => true;

    /// <summary>A stock row flattened, so it can be grouped by item, product, category or store.</summary>
    private sealed class StockRow
    {
        public Guid VariantId { get; init; }
        public Guid ProductId { get; init; }
        public Guid CategoryId { get; init; }
        public Guid StoreId { get; init; }
        public int OnHand { get; init; }
        public int ReorderPoint { get; init; }
        public decimal CostPrice { get; init; }
        public decimal SellingPrice { get; init; }
    }

    /// <summary>Units in or out of sales over the window: sold positive, returned negative.</summary>
    private sealed class Movement
    {
        public Guid VariantId { get; init; }
        public Guid StoreId { get; init; }
        public int Quantity { get; init; }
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
        var storeId = request.StoreId;
        if (storeId is { } id && !await _stores.Query().AnyAsync(s => s.Id == id, ct))
            // The tenant filter hides other tenants' stores, so a foreign id reads as unknown (404).
            throw new NotFoundException(ErrorCodes.Store.NotFound, "Store not found.");

        var stock = _stock.Query();
        if (storeId is { } only)
            stock = stock.Where(s => s.StoreId == only);

        var rows = stock.Select(s => new StockRow
        {
            VariantId = s.VariantId,
            ProductId = s.Variant!.ProductId,
            CategoryId = s.Variant.Product!.CategoryId,
            StoreId = s.StoreId,
            OnHand = s.QuantityOnHand,
            ReorderPoint = s.ReorderPoint,
            CostPrice = s.Variant.CostPrice,
            SellingPrice = s.Variant.SellingPrice
        });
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
        var returnedLines = _returnLines.Query().Where(l => l.Return!.ReturnDateTime >= since);
        if (storeId is { } window)
        {
            soldLines = soldLines.Where(l => l.Order!.StoreId == window);
            returnedLines = returnedLines.Where(l => l.Return!.StoreId == window);
        }

        // Slow movers: in stock in scope, and not sold in scope over the window (as the report has it).
        var soldVariants = soldLines.Select(l => l.VariantId);
        var slow = await inStock
            .Where(r => !soldVariants.Contains(r.VariantId))
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Select(r => r.VariantId).Distinct().Count(), Cost = g.Sum(r => r.OnHand * r.CostPrice) })
            .FirstOrDefaultAsync(ct);

        var runningOut = await RunningOutAsync(inStock, soldLines, returnedLines, ct);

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
                .Select(s => ToBreakdown(perStore.FirstOrDefault(p => p.Key == s.Key) ?? new Aggregate { Key = s.Key }, s.Value.Name))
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
            RunningOutCount = runningOut.Count,
            SlowMoverCount = slow?.Count ?? 0,
            SalesWindowDays = InventoryOverviewRules.SalesWindowDays,
            RunningOutDays = InventoryOverviewRules.RunningOutDays,
            RunningOut = runningOut.Items,
            Categories = categories
                .Select(c => ToBreakdown(c, categoryNames.GetValueOrDefault(c.Key, string.Empty)))
                .OrderByDescending(c => c.RetailValue).ThenBy(c => c.Name, StringComparer.Ordinal)
                .ToList(),
            Stores = stores,
            Value = CostVisible
                ? await ValueAsync(inStock, totals?.CostValue ?? 0m, totals?.RetailValue ?? 0m, slow?.Cost ?? 0m, ct)
                : null
        };
    }

    private static Task<List<Aggregate>> BreakdownAsync(IQueryable<IGrouping<Guid, StockRow>> groups, CancellationToken ct)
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

    private static InventoryBreakdownDto ToBreakdown(Aggregate a, string name) => new()
    {
        Id = a.Key,
        Name = name,
        ItemCount = a.ItemCount,
        Units = a.Units,
        LowCount = a.LowCount,
        OutCount = a.OutCount,
        CostValue = CostVisible ? MoneyMath.Round(a.CostValue) : null,
        RetailValue = MoneyMath.Round(a.RetailValue)
    };

    /// <summary>
    /// Items at a store, in stock, whose net sales there (sold minus returned) over the window would
    /// empty them within <see cref="InventoryOverviewRules.RunningOutDays"/>: on hand × window ≤ net × days.
    /// </summary>
    private async Task<(int Count, List<RunningOutItemDto> Items)> RunningOutAsync(
        IQueryable<StockRow> inStock, IQueryable<SalesOrderLine> soldLines, IQueryable<SalesReturnLine> returnedLines,
        CancellationToken ct)
    {
        var movements = soldLines
            .Select(l => new Movement { VariantId = l.VariantId, StoreId = l.Order!.StoreId, Quantity = l.Quantity })
            .Concat(returnedLines.Select(l => new Movement { VariantId = l.VariantId, StoreId = l.Return!.StoreId, Quantity = -l.Quantity }));
        var net = movements
            .GroupBy(m => new { m.VariantId, m.StoreId })
            .Select(g => new { g.Key.VariantId, g.Key.StoreId, Units = g.Sum(m => m.Quantity) })
            .Where(x => x.Units > 0);

        var candidates =
            from r in inStock
            join n in net on new { r.VariantId, r.StoreId } equals new { n.VariantId, n.StoreId }
            where r.OnHand * InventoryOverviewRules.SalesWindowDays <= n.Units * InventoryOverviewRules.RunningOutDays
            select new { r.VariantId, r.StoreId, r.OnHand, n.Units };

        var count = await candidates.CountAsync(ct);
        if (count == 0) return (0, new List<RunningOutItemDto>());

        var top = await candidates
            .OrderBy(c => (decimal)c.OnHand / c.Units).ThenBy(c => c.VariantId).ThenBy(c => c.StoreId)
            .Take(InventoryOverviewRules.TopListSize)
            .ToListAsync(ct);

        var names = await NamesAsync(top.Select(t => t.VariantId), ct);
        var storeIds = top.Select(t => t.StoreId).Distinct().ToList();
        var storeNames = await _stores.Query().Where(s => storeIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name, ct);

        return (count, top.Select(t => new RunningOutItemDto
        {
            VariantId = t.VariantId,
            ProductName = names.GetValueOrDefault(t.VariantId)?.ProductName ?? string.Empty,
            Sku = names.GetValueOrDefault(t.VariantId)?.Sku ?? string.Empty,
            StoreId = t.StoreId,
            Store = storeNames.GetValueOrDefault(t.StoreId, string.Empty),
            OnHand = t.OnHand,
            UnitsPerDay = InventoryOverviewRules.UnitsPerDay(t.Units),
            DaysOfCover = InventoryOverviewRules.DaysOfCover(t.OnHand, t.Units) ?? 0m
        }).ToList());
    }

    private async Task<InventoryValueSummaryDto> ValueAsync(
        IQueryable<StockRow> inStock, decimal cost, decimal retail, decimal slowCost, CancellationToken ct)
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
