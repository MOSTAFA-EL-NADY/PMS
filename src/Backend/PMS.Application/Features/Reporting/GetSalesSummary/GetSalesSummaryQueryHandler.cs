using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Reporting.Common;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetSalesSummary;

public class GetSalesSummaryQueryHandler : IRequestHandler<GetSalesSummaryQuery, SalesSummaryDto>
{
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<SalesOrderLine> _orderLines;
    private readonly IGenericRepository<Payment> _payments;
    private readonly IGenericRepository<SalesReturn> _returns;
    private readonly IGenericRepository<SalesReturnLine> _returnLines;

    public GetSalesSummaryQueryHandler(
        IGenericRepository<SalesOrder> orders, IGenericRepository<SalesOrderLine> orderLines,
        IGenericRepository<Payment> payments, IGenericRepository<SalesReturn> returns,
        IGenericRepository<SalesReturnLine> returnLines)
    {
        _orders = orders; _orderLines = orderLines; _payments = payments; _returns = returns; _returnLines = returnLines;
    }

    public async Task<SalesSummaryDto> Handle(GetSalesSummaryQuery request, CancellationToken ct)
    {
        var from = ReportMath.AsUtc(request.From);
        var to = ReportMath.AsUtc(request.To);
        var (prevFrom, prevTo) = ReportMath.PreviousPeriod(from, to);

        var (current, estimated) = await TotalsAsync(from, to, request.StoreId, ct);
        var (previous, _) = await TotalsAsync(prevFrom, prevTo, request.StoreId, ct);

        return new SalesSummaryDto
        {
            From = from,
            To = to,
            Current = current,
            Previous = previous,
            PaymentMix = await PaymentMixAsync(from, to, request.StoreId, ct),
            HasEstimatedCost = estimated
        };
    }

    private async Task<(PeriodTotalsDto Totals, bool CostEstimated)> TotalsAsync(
        DateTime from, DateTime to, Guid? storeId, CancellationToken ct)
    {
        var sales = await _orders.Query().Sold(from, to, storeId)
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Gross = g.Sum(o => o.SubTotal), Tax = g.Sum(o => o.TaxTotal) })
            .FirstOrDefaultAsync(ct);
        var soldLines = await _orderLines.Query().SoldLines(from, to, storeId)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Units = g.Sum(l => l.Quantity),
                Cost = g.Sum(l => l.UnitCost * l.Quantity),
                Estimated = g.Max(l => l.IsCostEstimated ? 1 : 0)
            })
            .FirstOrDefaultAsync(ct);
        var returns = await _returns.Query().Returned(from, to, storeId)
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Refunded = g.Sum(r => r.RefundTotal) })
            .FirstOrDefaultAsync(ct);
        var returnedLines = await _returnLines.Query().ReturnedLines(from, to, storeId)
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

    private async Task<List<PaymentMixDto>> PaymentMixAsync(DateTime from, DateTime to, Guid? storeId, CancellationToken ct)
    {
        var soldOrders = _orders.Query().Sold(from, to, storeId).Select(o => o.Id);
        var received = await _payments.Query()
            .Where(p => soldOrders.Contains(p.OrderId))
            .GroupBy(p => p.Method)
            .Select(g => new { Method = g.Key, Amount = g.Sum(p => p.Amount) })
            .ToDictionaryAsync(x => x.Method, x => x.Amount, ct);
        var refunded = await _returns.Query().Returned(from, to, storeId)
            .GroupBy(r => r.RefundMethod)
            .Select(g => new { Method = g.Key, Amount = g.Sum(r => r.RefundTotal) })
            .ToDictionaryAsync(x => x.Method, x => x.Amount, ct);

        return Enum.GetValues<PaymentMethod>().Select(method =>
        {
            var inAmount = received.GetValueOrDefault(method);
            var outAmount = refunded.GetValueOrDefault(method);
            return new PaymentMixDto
            {
                Method = PaymentMethodCodes.ToCode(method),
                Received = inAmount,
                Refunded = outAmount,
                Net = inAmount - outAmount
            };
        }).ToList();
    }
}
