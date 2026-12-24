using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.Common;

/// <summary>One item's stock in scope, valued at its current cost and selling price.</summary>
public sealed class StockValueRow
{
    public Guid VariantId { get; init; }
    public int OnHand { get; init; }
    public decimal CostValue { get; init; }
    public decimal RetailValue { get; init; }
}

/// <summary>
/// The stock valuation and slow movers, as queries the paged screen and the bulk export share, so the
/// export holds exactly the screen's rows in the screen's order: most money tied up first, then the
/// variant id (descending), which is also the bulk lists' seek key.
/// </summary>
public static class StockValueRows
{
    /// <summary>
    /// Every item in stock in scope, grouped per item (not ordered). Units are added up first and
    /// valued once per item afterwards (an item has one cost): summing a per-row value that reads the
    /// variant inside the GROUP BY makes EF compute each sum in its own correlated subquery.
    /// </summary>
    public static IQueryable<StockValueRow> Valuation(
        IQueryable<InventoryStock> stock, IQueryable<ProductVariant> variants, Guid? storeId)
        => Valued(InScope(stock, storeId), variants);

    /// <summary>The sale lines that count for "last sold": not voided, in the store when one is given.</summary>
    public static IQueryable<SalesOrderLine> SoldLines(IQueryable<SalesOrderLine> lines, Guid? storeId)
    {
        var sold = lines.Where(l => l.Order!.Status != OrderStatus.Voided);
        return storeId is { } store ? sold.Where(l => l.Order!.StoreId == store) : sold;
    }

    /// <summary>
    /// Items in stock in scope with no sale line since <paramref name="since"/> (grouped, not ordered).
    /// Written as NOT EXISTS on purpose: <c>!soldIds.Contains(id)</c> becomes <c>NOT IN (subquery)</c>,
    /// which PostgreSQL can't turn into an anti-join; once the sold ids outgrow work_mem (180 days of a
    /// busy shop) it rescans them for every stock row and the report times out.
    /// </summary>
    public static IQueryable<StockValueRow> SlowMovers(
        IQueryable<InventoryStock> stock, IQueryable<ProductVariant> variants,
        IQueryable<SalesOrderLine> soldLines, Guid? storeId, DateTime since)
        => Valued(InScope(stock, storeId)
            .Where(s => !soldLines.Any(l => l.VariantId == s.VariantId && l.Order!.TransactionDateTime >= since)), variants);

    /// <summary>Stock rows that hold something (negative balances aren't stock to value), in one store or all.</summary>
    private static IQueryable<InventoryStock> InScope(IQueryable<InventoryStock> stock, Guid? storeId)
    {
        var rows = stock.Where(s => s.QuantityOnHand > 0);
        return storeId is { } id && id != Guid.Empty ? rows.Where(s => s.StoreId == id) : rows;
    }

    private static IQueryable<StockValueRow> Valued(IQueryable<InventoryStock> rows, IQueryable<ProductVariant> variants)
        => from u in rows.GroupBy(s => s.VariantId).Select(g => new { VariantId = g.Key, OnHand = g.Sum(s => s.QuantityOnHand) })
           join v in variants on u.VariantId equals v.Id
           select new StockValueRow
           {
               VariantId = u.VariantId,
               OnHand = u.OnHand,
               CostValue = u.OnHand * v.CostPrice,
               RetailValue = u.OnHand * v.SellingPrice
           };

    /// <summary>Most money tied up first; ties by variant id, descending (the bulk lists' seek key).</summary>
    public static IOrderedQueryable<StockValueRow> MostValueFirst(this IQueryable<StockValueRow> rows)
        => rows.OrderByDescending(x => x.CostValue).ThenByDescending(x => x.VariantId);

    /// <summary>The rows after <paramref name="cursor"/> in <see cref="MostValueFirst"/> order.</summary>
    public static IQueryable<StockValueRow> After(this IQueryable<StockValueRow> rows, CursorKey? cursor)
    {
        if (cursor is not { Value: { } value, Id: var id }) return rows;
        return rows.Where(x => x.CostValue < value || (x.CostValue == value && x.VariantId.CompareTo(id) < 0));
    }

    /// <summary>The cursor that continues after <paramref name="row"/>.</summary>
    public static CursorKey KeyOf(StockValueRow row) => new(row.VariantId, row.CostValue);

    public static async Task<List<InventoryValuationRowDto>> ToValuationRowsAsync(
        this List<StockValueRow> items, IGenericRepository<ProductVariant> variants, CancellationToken ct)
    {
        var info = await variants.LoadAsync(items.Select(x => x.VariantId), ct);
        return items.Select(x =>
        {
            var variant = info.GetValueOrDefault(x.VariantId);
            return new InventoryValuationRowDto
            {
                VariantId = x.VariantId,
                ProductName = variant?.ProductName ?? string.Empty,
                Sku = variant?.Sku ?? string.Empty,
                OnHand = x.OnHand,
                UnitCost = variant?.CostPrice ?? 0,
                SellingPrice = variant?.SellingPrice ?? 0,
                CostValue = ReportMath.Money(x.CostValue),
                RetailValue = ReportMath.Money(x.RetailValue)
            };
        }).ToList();
    }

    /// <summary>A page of slow movers with their names and last sale (in scope); cost only when visible.</summary>
    public static async Task<List<SlowMoverDto>> ToSlowMoverRowsAsync(
        this List<StockValueRow> items, IGenericRepository<ProductVariant> variants,
        IQueryable<SalesOrderLine> soldLines, IQueryable<SalesOrder> orders, bool costVisible, CancellationToken ct)
    {
        var ids = items.Select(x => x.VariantId).ToList();
        var info = await variants.LoadAsync(ids, ct);
        // The sale joined, not navigated: a Max over the navigation inside GroupBy looked each item's
        // sales up on its own, 12 s for 5,000 items of a big shop (regression B03).
        var lastSold = await (
                from l in soldLines.Where(l => ids.Contains(l.VariantId))
                join o in orders on l.OrderId equals o.Id
                select new { l.VariantId, At = o.TransactionDateTime })
            .GroupBy(x => x.VariantId)
            .Select(g => new { VariantId = g.Key, At = g.Max(x => x.At) })
            .ToDictionaryAsync(x => x.VariantId, x => x.At, ct);
        return items.Select(x =>
        {
            var variant = info.GetValueOrDefault(x.VariantId);
            return new SlowMoverDto
            {
                VariantId = x.VariantId,
                ProductName = variant?.ProductName ?? string.Empty,
                Sku = variant?.Sku ?? string.Empty,
                OnHand = x.OnHand,
                CostValue = costVisible ? ReportMath.Money(x.CostValue) : null,
                LastSoldAt = lastSold.TryGetValue(x.VariantId, out var at) ? at : null
            };
        }).ToList();
    }
}
