using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.Common;

/// <summary>The sales tables a period's totals are read from.</summary>
public sealed record SalesRepositories(
    IGenericRepository<SalesOrder> Orders, IGenericRepository<SalesOrderLine> OrderLines,
    IGenericRepository<SalesReturn> Returns, IGenericRepository<SalesReturnLine> ReturnLines);

/// <summary>
/// A period's sales totals (net sales, cost of goods, gross profit…) — the one calculation the
/// sales summary and the profit report share, so they can never disagree.
/// </summary>
public static class PeriodTotals
{
    public static async Task<(PeriodTotalsDto Totals, bool CostEstimated)> ComputeAsync(
        this SalesRepositories repos, DateTime from, DateTime to, Guid? storeId, CancellationToken ct)
    {
        var sales = await repos.Orders.Query().Sold(from, to, storeId)
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Gross = g.Sum(o => o.SubTotal - o.DiscountTotal), Discounts = g.Sum(o => o.DiscountTotal), Tax = g.Sum(o => o.TaxTotal) })
            .FirstOrDefaultAsync(ct);
        var soldLines = await repos.OrderLines.Query().SoldLines(from, to, storeId)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Units = g.Sum(l => l.Quantity),
                Cost = g.Sum(l => l.UnitCost * l.Quantity),
                Estimated = g.Max(l => l.IsCostEstimated ? 1 : 0)
            })
            .FirstOrDefaultAsync(ct);
        var returns = await repos.Returns.Query().Returned(from, to, storeId)
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Refunded = g.Sum(r => r.RefundTotal) })
            .FirstOrDefaultAsync(ct);
        var returnedLines = await repos.ReturnLines.Query().ReturnedLines(from, to, storeId)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Units = g.Sum(l => l.Quantity),
                Net = g.Sum(l => l.Quantity * (l.OriginalLine!.LineTotal - l.OriginalLine.TaxAmount) / l.OriginalLine.Quantity),
                Cost = g.Sum(l => l.Quantity * l.OriginalLine!.UnitCost),
                Estimated = g.Max(l => l.OriginalLine!.IsCostEstimated ? 1 : 0)
            })
            .FirstOrDefaultAsync(ct);

        var saleCount = sales?.Count ?? 0;
        var gross = sales?.Gross ?? 0;
        var refundNet = ReportMath.Money(returnedLines?.Net ?? 0);
        var netSales = gross - refundNet;
        var cost = ReportMath.Money((soldLines?.Cost ?? 0) - (returnedLines?.Cost ?? 0));
        var profit = netSales - cost;

        var totals = new PeriodTotalsDto
        {
            SaleCount = saleCount,
            ItemsSold = soldLines?.Units ?? 0,
            ItemsReturned = returnedLines?.Units ?? 0,
            GrossSales = gross,
            Discounts = sales?.Discounts ?? 0,
            TaxCollected = sales?.Tax ?? 0,
            ReturnCount = returns?.Count ?? 0,
            RefundTotal = returns?.Refunded ?? 0,
            RefundNet = refundNet,
            NetSales = netSales,
            AverageSale = saleCount == 0 ? 0 : ReportMath.Money(gross / saleCount),
            CostOfGoods = cost,
            GrossProfit = profit,
            MarginPercent = ReportMath.MarginPercent(profit, netSales)
        };
        var estimated = (soldLines?.Estimated ?? 0) == 1 || (returnedLines?.Estimated ?? 0) == 1;
        return (totals, estimated);
    }
}
