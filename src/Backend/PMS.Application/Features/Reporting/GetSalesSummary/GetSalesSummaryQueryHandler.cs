using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetSalesSummary;

public class GetSalesSummaryQueryHandler : IRequestHandler<GetSalesSummaryQuery, SalesSummaryDto>
{
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<SalesOrderLine> _orderLines;
    private readonly IGenericRepository<Payment> _payments;
    private readonly IGenericRepository<SalesReturn> _returns;
    private readonly IGenericRepository<SalesReturnLine> _returnLines;
    private readonly ICurrentUserPermissions _permissions;

    public GetSalesSummaryQueryHandler(
        IGenericRepository<SalesOrder> orders, IGenericRepository<SalesOrderLine> orderLines,
        IGenericRepository<Payment> payments, IGenericRepository<SalesReturn> returns,
        IGenericRepository<SalesReturnLine> returnLines, ICurrentUserPermissions permissions)
    {
        _orders = orders; _orderLines = orderLines; _payments = payments; _returns = returns; _returnLines = returnLines;
        _permissions = permissions;
    }

    public async Task<SalesSummaryDto> Handle(GetSalesSummaryQuery request, CancellationToken ct)
    {
        var from = ReportMath.AsUtc(request.From);
        var to = ReportMath.AsUtc(request.To);
        var (prevFrom, prevTo) = ReportMath.PreviousPeriod(from, to);

        var repos = new SalesRepositories(_orders, _orderLines, _returns, _returnLines);
        var (current, estimated, outstanding, partiallyPaid) = await repos.ComputeAsync(from, to, request.StoreId, ct);
        var (previous, _, _, _) = await repos.ComputeAsync(prevFrom, prevTo, request.StoreId, ct);
        // Cost and margin go out only with catalog.cost.view (CLAUDE.md, RBAC phase 4).
        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        var grossProfitChange = ReportMath.PercentChange(current.GrossProfit.GetValueOrDefault(), previous.GrossProfit.GetValueOrDefault());
        if (!costVisible)
        {
            foreach (var totals in new[] { current, previous }) HideCost(totals);
            grossProfitChange = null;
            estimated = false;
        }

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
                GrossProfit = grossProfitChange,
                RefundTotal = ReportMath.PercentChange(current.RefundTotal, previous.RefundTotal)
            },
            PaymentMix = await PaymentMixAsync(from, to, request.StoreId, ct),
            OutstandingBalance = outstanding,
            PartiallyPaidCount = partiallyPaid,
            HasEstimatedCost = estimated
        };
    }

    private static void HideCost(PeriodTotalsDto totals)
    {
        totals.CostOfGoods = null;
        totals.GrossProfit = null;
        totals.MarginPercent = null;
    }

    private async Task<List<PaymentMixDto>> PaymentMixAsync(DateTime from, DateTime to, Guid? storeId, CancellationToken ct)
    {
        // Money counts on the day it was taken: the rest of a sale paid in part on the day it was
        // collected, not the day of the sale. Voided sales' payments went back, so they don't count.
        var taken = _payments.Query().Where(p => p.PaidAt >= from && p.PaidAt < to);
        Dictionary<PaymentMethod, decimal> received;
        if (storeId is { } store && store != Guid.Empty)
        {
            received = await ByMethodAsync(taken.Where(p => p.Order!.StoreId == store && p.Order.Status != OrderStatus.Voided), ct);
        }
        else
        {
            // Everything taken less the few voided sales' payments: leaving the voided ones out one by
            // one looks up the sale of every payment of the period (regression B10).
            received = await ByMethodAsync(taken, ct);
            foreach (var (method, amount) in await ByMethodAsync(taken.Where(p => p.Order!.Status == OrderStatus.Voided), ct))
                received[method] = received.GetValueOrDefault(method) - amount;
        }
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

    private static Task<Dictionary<PaymentMethod, decimal>> ByMethodAsync(IQueryable<Payment> payments, CancellationToken ct)
        => payments.GroupBy(p => p.Method)
            .Select(g => new { Method = g.Key, Amount = g.Sum(p => p.Amount) })
            .ToDictionaryAsync(x => x.Method, x => x.Amount, ct);
}
