using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;

namespace PMS.Application.Features.Reporting.Common;

/// <summary>
/// One sold or returned line, as reports add them up: a sale line counts positive, a returned line
/// negative (on the day of the return). Money is tax-exclusive; cost is the cost at the time of sale.
/// Deliberately carries no catalog data (category, names): joining ProductVariants / Products here
/// lets PostgreSQL pick a Products × SalesOrders plan on freshly loaded rows (every key shares the
/// constant TenantID), ~1 s instead of ~5 ms. Group by variant first; join the catalog afterwards.
/// </summary>
public sealed class LineFact
{
    public Guid VariantId { get; init; }
    public int Quantity { get; init; }
    public decimal NetSales { get; init; }
    public decimal Cost { get; init; }
    public bool CostEstimated { get; init; }
}

/// <summary>
/// The rules every report shares, so they all agree: what counts as a sale (completed — voids are
/// out), when a return counts (its own date and store) and how much of a refund comes off sales
/// (the tax-exclusive share of the original line). Queries only — nothing is loaded here.
/// </summary>
public static class SalesFacts
{
    /// <summary>Sales made in [from, to) — every status but Voided — in one store or all.</summary>
    public static IQueryable<SalesOrder> Sold(this IQueryable<SalesOrder> orders, DateTime from, DateTime to, Guid? storeId)
    {
        var query = orders.Where(o => o.Status != OrderStatus.Voided
                                      && o.TransactionDateTime >= from && o.TransactionDateTime < to);
        return storeId is { } id && id != Guid.Empty ? query.Where(o => o.StoreId == id) : query;
    }

    /// <summary>Returns taken in [from, to), in the store that took them back (or all stores).</summary>
    public static IQueryable<SalesReturn> Returned(this IQueryable<SalesReturn> returns, DateTime from, DateTime to, Guid? storeId)
    {
        var query = returns.Where(r => r.ReturnDateTime >= from && r.ReturnDateTime < to);
        return storeId is { } id && id != Guid.Empty ? query.Where(r => r.StoreId == id) : query;
    }

    /// <summary>Sale lines of <see cref="Sold"/> sales.</summary>
    public static IQueryable<SalesOrderLine> SoldLines(this IQueryable<SalesOrderLine> lines, DateTime from, DateTime to, Guid? storeId)
    {
        var query = lines.Where(l => l.Order!.Status != OrderStatus.Voided
                                     && l.Order.TransactionDateTime >= from && l.Order.TransactionDateTime < to);
        return storeId is { } id && id != Guid.Empty ? query.Where(l => l.Order!.StoreId == id) : query;
    }

    /// <summary>Lines of <see cref="Returned"/> returns.</summary>
    public static IQueryable<SalesReturnLine> ReturnedLines(this IQueryable<SalesReturnLine> lines, DateTime from, DateTime to, Guid? storeId)
    {
        var query = lines.Where(l => l.Return!.ReturnDateTime >= from && l.Return.ReturnDateTime < to);
        return storeId is { } id && id != Guid.Empty ? query.Where(l => l.Return!.StoreId == id) : query;
    }

    /// <summary>
    /// Sold lines and returned lines of the period as one stream of <see cref="LineFact"/>s
    /// (returns negative), ready to group by item.
    /// </summary>
    public static IQueryable<LineFact> LineFacts(
        IGenericRepository<SalesOrderLine> saleLines, IGenericRepository<SalesReturnLine> returnLines,
        DateTime from, DateTime to, Guid? storeId)
    {
        var sold = saleLines.Query().SoldLines(from, to, storeId).Select(l => new LineFact
        {
            VariantId = l.VariantId,
            Quantity = l.Quantity,
            NetSales = l.LineTotal - l.TaxAmount,
            Cost = l.UnitCost * l.Quantity,
            CostEstimated = l.IsCostEstimated
        });
        var returned = returnLines.Query().ReturnedLines(from, to, storeId).Select(l => new LineFact
        {
            VariantId = l.VariantId,
            Quantity = -l.Quantity,
            NetSales = -(l.Quantity * (l.OriginalLine!.LineTotal - l.OriginalLine.TaxAmount) / l.OriginalLine.Quantity),
            Cost = -(l.Quantity * l.OriginalLine.UnitCost),
            CostEstimated = l.OriginalLine.IsCostEstimated
        });
        return sold.Concat(returned);
    }

    /// <summary>The tax-exclusive share of a returned line's refund (what comes off sales).</summary>
    public static IQueryable<decimal> RefundNet(this IQueryable<SalesReturnLine> lines)
        => lines.Select(l => l.Quantity * (l.OriginalLine!.LineTotal - l.OriginalLine.TaxAmount) / l.OriginalLine.Quantity);
}

/// <summary>Current name, SKU and prices of a page of items — report rows carry ids only until then.</summary>
public static class VariantLookup
{
    public sealed record Info(string ProductName, string Sku, decimal CostPrice, decimal SellingPrice);

    public static Task<Dictionary<Guid, Info>> LoadAsync(
        this IGenericRepository<ProductVariant> variants, IEnumerable<Guid> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        return variants.Query()
            .Where(v => list.Contains(v.Id))
            .Select(v => new { v.Id, Info = new Info(v.Product!.Name, v.Sku, v.CostPrice, v.SellingPrice) })
            .ToDictionaryAsync(x => x.Id, x => x.Info, ct);
    }
}
