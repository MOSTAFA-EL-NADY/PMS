using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using PMS.Domain.Entities;

namespace PMS.Application.Features.InventoryControl.Common;

/// <summary>One category at one store: what its <see cref="StockPosition"/>s add up to.</summary>
public sealed class StockPositionCell
{
    public Guid CategoryId { get; init; }
    public Guid StoreId { get; init; }
    /// <summary>Positions: one per item at the store, a never-stocked active item included.</summary>
    public int Positions { get; init; }
    public int Units { get; init; }
    public int InStock { get; init; }
    public int Low { get; init; }
    public int Out { get; init; }
    public int Negative { get; init; }
    public decimal CostValue { get; init; }
    public decimal RetailValue { get; init; }
}

/// <summary>One category: how many items and products have a position in scope.</summary>
public sealed record StockPositionCategory(Guid CategoryId, int Items, int Products);

/// <summary>
/// Counts and sums over <see cref="StockPositions"/> without building the positions (regression
/// B04, B11). A never-stocked position is an active item at an active store with no stock row, at
/// zero: it adds one position and one "out" and nothing else. So the stock rows are added up, and
/// the never-stocked positions are counted as (active items × active stores) − (stock rows that
/// pair an active item with an active store). Same figures as grouping the positions, without the
/// item × store pairs, which a 120,000-item shop with six branches has 720,000 of.
/// </summary>
public static class StockPositionStats
{
    private sealed class FlatRow
    {
        public Guid CategoryId { get; init; }
        public Guid StoreId { get; init; }
        public bool ActivePair { get; init; }
        public int OnHand { get; init; }
        public int ReorderPoint { get; init; }
        public decimal CostPrice { get; init; }
        public decimal SellingPrice { get; init; }
    }

    private sealed class StockRowCell
    {
        public Guid CategoryId { get; init; }
        public Guid StoreId { get; init; }
        public int Rows { get; init; }
        public int ActivePairs { get; init; }
        public int Units { get; init; }
        public int InStock { get; init; }
        public int Low { get; init; }
        public int Out { get; init; }
        public int Negative { get; init; }
        public decimal CostValue { get; init; }
        public decimal RetailValue { get; init; }
    }

    /// <summary>Stock rows in scope (the store's, when given).</summary>
    public static IQueryable<InventoryStock> RowsInScope(IQueryable<InventoryStock> stock, Guid? storeId)
        => storeId is { } only ? stock.Where(s => s.StoreId == only) : stock;

    /// <summary>
    /// Every (category, store) cell in scope with its positions added up: three small queries
    /// (stock rows by cell, active items by category, the stores).
    /// </summary>
    public static async Task<List<StockPositionCell>> CellsAsync(
        IQueryable<InventoryStock> stock, IQueryable<ProductVariant> variants, IQueryable<Product> products,
        IQueryable<Store> stores, Guid? storeId, CancellationToken ct)
    {
        // Explicit joins into a flat row first: an aggregate over a navigation inside GroupBy becomes a
        // correlated subquery per cell, which took 18 s on a 120,000-item shop.
        var rows = await (
                from s in RowsInScope(stock, storeId)
                join v in variants on s.VariantId equals v.Id
                join p in products on v.ProductId equals p.Id
                join st in stores on s.StoreId equals st.Id
                select new FlatRow
                {
                    CategoryId = p.CategoryId,
                    StoreId = s.StoreId,
                    ActivePair = v.IsActive && st.IsActive,
                    OnHand = s.QuantityOnHand,
                    ReorderPoint = s.ReorderPoint,
                    CostPrice = v.CostPrice,
                    SellingPrice = v.SellingPrice
                })
            .GroupBy(r => new { r.CategoryId, r.StoreId })
            .Select(g => new StockRowCell
            {
                CategoryId = g.Key.CategoryId,
                StoreId = g.Key.StoreId,
                Rows = g.Count(),
                ActivePairs = g.Count(r => r.ActivePair),
                Units = g.Sum(r => r.OnHand > 0 ? r.OnHand : 0),
                InStock = g.Count(r => r.OnHand > 0 && r.OnHand > r.ReorderPoint),
                Low = g.Count(r => r.OnHand > 0 && r.OnHand <= r.ReorderPoint),
                Out = g.Count(r => r.OnHand <= 0),
                Negative = g.Count(r => r.OnHand < 0),
                CostValue = g.Sum(r => r.OnHand > 0 ? r.OnHand * r.CostPrice : 0m),
                RetailValue = g.Sum(r => r.OnHand > 0 ? r.OnHand * r.SellingPrice : 0m)
            })
            .ToListAsync(ct);

        var activeByCategory = await (
                from v in variants.Where(v => v.IsActive)
                join p in products on v.ProductId equals p.Id
                select new { p.CategoryId })
            .GroupBy(v => v.CategoryId)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Count, ct);
        var activeStores = await ActiveStoreIdsAsync(stores, storeId, ct);

        var cells = new Dictionary<(Guid, Guid), StockPositionCell>();
        foreach (var r in rows)
        {
            var missing = activeStores.Contains(r.StoreId)
                ? activeByCategory.GetValueOrDefault(r.CategoryId) - r.ActivePairs
                : 0;
            cells[(r.CategoryId, r.StoreId)] = new StockPositionCell
            {
                CategoryId = r.CategoryId, StoreId = r.StoreId,
                Positions = r.Rows + missing, Units = r.Units, InStock = r.InStock, Low = r.Low,
                Out = r.Out + missing, Negative = r.Negative, CostValue = r.CostValue, RetailValue = r.RetailValue
            };
        }
        // A category with active items and no stock row at an active store: all of them are out there.
        foreach (var (categoryId, count) in activeByCategory)
            foreach (var store in activeStores)
                if (count > 0 && !cells.ContainsKey((categoryId, store)))
                    cells[(categoryId, store)] = new StockPositionCell
                    {
                        CategoryId = categoryId, StoreId = store, Positions = count, Out = count
                    };
        return cells.Values.ToList();
    }

    /// <summary>
    /// Per category, the items and products that have a position in scope: the active ones (when an
    /// active store is in scope) and the inactive ones that still have a stock row in scope.
    /// </summary>
    public static async Task<List<StockPositionCategory>> CategoriesAsync(
        IQueryable<InventoryStock> stock, IQueryable<ProductVariant> variants, IQueryable<Product> products, IQueryable<Store> stores,
        Guid? storeId, CancellationToken ct)
    {
        var anyActiveStore = (await ActiveStoreIdsAsync(stores, storeId, ct)).Count > 0;
        var rows = RowsInScope(stock, storeId);
        return await (
                from v in variants.Where(v => (anyActiveStore && v.IsActive) || rows.Any(s => s.VariantId == v.Id))
                join p in products on v.ProductId equals p.Id
                select new { p.CategoryId, v.ProductId })
            .GroupBy(v => v.CategoryId)
            .Select(g => new StockPositionCategory(g.Key, g.Count(), g.Select(v => v.ProductId).Distinct().Count()))
            .ToListAsync(ct);
    }

    /// <summary>
    /// How many positions match a list's filters: <paramref name="matches"/> narrows the items (search,
    /// category) and <paramref name="status"/> the status. Low and in stock are stock rows only; all
    /// and out also count the never-stocked positions.
    /// </summary>
    public static async Task<int> CountAsync(
        IQueryable<InventoryStock> stock, IQueryable<ProductVariant> variants, IQueryable<Store> stores,
        Guid? storeId, Expression<Func<ProductVariant, bool>>? matches, string? status, CancellationToken ct)
    {
        var items = matches is null ? variants : variants.Where(matches);
        var rows = RowsInScope(stock, storeId).Where(s => items.Any(v => v.Id == s.VariantId));

        var matching = await (status is null ? rows : rows.WhereStatus(status)).CountAsync(ct);
        if (status is not null && status != StockStatusCodes.Out) return matching;

        var activeStores = await ActiveStoreIdsAsync(stores, storeId, ct);
        if (activeStores.Count == 0) return matching;
        var activeItems = await items.CountAsync(v => v.IsActive, ct);
        var activePairs = await rows.CountAsync(s => s.Variant!.IsActive && activeStores.Contains(s.StoreId), ct);
        return matching + activeItems * activeStores.Count - activePairs;
    }

    private static Task<List<Guid>> ActiveStoreIdsAsync(IQueryable<Store> stores, Guid? storeId, CancellationToken ct)
    {
        var active = stores.Where(s => s.IsActive);
        if (storeId is { } only) active = active.Where(s => s.Id == only);
        return active.Select(s => s.Id).ToListAsync(ct);
    }
}
