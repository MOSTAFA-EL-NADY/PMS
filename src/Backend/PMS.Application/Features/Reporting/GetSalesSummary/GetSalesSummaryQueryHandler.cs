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

        var repos = new SalesRepositories(_orders, _orderLines, _returns, _returnLines);
        var (current, estimated) = await repos.ComputeAsync(from, to, request.StoreId, ct);
        var (previous, _) = await repos.ComputeAsync(prevFrom, prevTo, request.StoreId, ct);

        return new SalesSummaryDto
        {
            From = from,
            To = to,
            Current = current,
            Previous = previous,
            Changes = new SalesChangesDto
            {
                NetSales = ReportMath.PercentChange(current.NetSales, previous.NetSales),
                SaleCount = ReportMath.PercentChange(current.SaleCount, previous.SaleCount),
                AverageSale = ReportMath.PercentChange(current.AverageSale, previous.AverageSale),
                GrossProfit = ReportMath.PercentChange(current.GrossProfit, previous.GrossProfit),
                RefundTotal = ReportMath.PercentChange(current.RefundTotal, previous.RefundTotal)
            },
            PaymentMix = await PaymentMixAsync(from, to, request.StoreId, ct),
            OutstandingBalance = await _orders.Query().Sold(from, to, request.StoreId).SumAsync(o => o.BalanceDue, ct),
            PartiallyPaidCount = await _orders.Query().Sold(from, to, request.StoreId).CountAsync(o => o.BalanceDue > 0, ct),
            HasEstimatedCost = estimated
        };
    }

    private async Task<List<PaymentMixDto>> PaymentMixAsync(DateTime from, DateTime to, Guid? storeId, CancellationToken ct)
    {
        // Money counts on the day it was taken: the rest of a sale paid in part on the day it was
        // collected, not the day of the sale. Voided sales' payments went back, so they don't count.
        var received = await _payments.Query()
            .Where(p => p.PaidAt >= from && p.PaidAt < to && p.Order!.Status != OrderStatus.Voided)
            .Where(p => storeId == null || storeId == Guid.Empty || p.Order!.StoreId == storeId)
            .GroupBy(p => p.Method)
            .Select(g => new { Method = g.Key, Amount = g.Sum(p => p.Amount) })
            .ToDictionaryAsync(x => x.Method, x => x.Amount, ct);
        var refunded = await _returns.Query().Returned(from, to, storeId)
            .GroupBy(r => r.RefundMethod)
            // What came off a customer's debt was never paid back.
            .Select(g => new { Method = g.Key, Amount = g.Sum(r => r.RefundTotal - r.PointsRefundValue - r.CreditedToBalance) })
            .ToDictionaryAsync(x => x.Method, x => x.Amount, ct);
        // What was paid in points went back as points.
        refunded[PaymentMethod.Points] = refunded.GetValueOrDefault(PaymentMethod.Points)
            + await _returns.Query().Returned(from, to, storeId).SumAsync(r => r.PointsRefundValue, ct);

        var receivedTotal = received.Values.Sum(v => Math.Max(v, 0));
        return Enum.GetValues<PaymentMethod>().Select(method =>
        {
            var inAmount = received.GetValueOrDefault(method);
            var outAmount = refunded.GetValueOrDefault(method);
            return new PaymentMixDto
            {
                Method = PaymentMethodCodes.ToCode(method),
                Received = inAmount,
                Refunded = outAmount,
                Net = inAmount - outAmount,
                SharePercent = ReportMath.SharePercent(inAmount, receivedTotal)
            };
        }).ToList();
    }
}
