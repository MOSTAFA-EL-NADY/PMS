using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Time;
using PMS.Application.Features.Expenses.Common;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetProfitReport;

public class GetProfitReportQueryHandler : IRequestHandler<GetProfitReportQuery, ProfitReportDto>
{
    private readonly SalesRepositories _sales;
    private readonly IGenericRepository<Expense> _expenses;
    private readonly IBusinessTimeZones _zones;

    public GetProfitReportQueryHandler(
        IGenericRepository<SalesOrder> orders, IGenericRepository<SalesOrderLine> orderLines,
        IGenericRepository<SalesReturn> returns, IGenericRepository<SalesReturnLine> returnLines,
        IGenericRepository<Expense> expenses, IBusinessTimeZones zones)
    {
        _sales = new SalesRepositories(orders, orderLines, returns, returnLines);
        _expenses = expenses;
        _zones = zones;
    }

    public async Task<ProfitReportDto> Handle(GetProfitReportQuery request, CancellationToken ct)
    {
        var from = ReportMath.AsUtc(request.From);
        var to = ReportMath.AsUtc(request.To);
        var (prevFrom, prevTo) = ReportMath.PreviousPeriod(from, to);
        var zone = ReportMath.Zone(await _zones.ForStoreAsync(request.StoreId, ct));
        var storeId = ExpenseRules.StoreOrNull(request.StoreId);

        var (current, estimated) = await TotalsAsync(from, to, storeId, zone, ct);
        var (previous, _) = await TotalsAsync(prevFrom, prevTo, storeId, zone, ct);
        return new ProfitReportDto
        {
            From = from, To = to, Current = current, Previous = previous,
            Changes = new ProfitChangesDto
            {
                NetSales = ReportMath.PercentChange(current.NetSales, previous.NetSales),
                GrossProfit = ReportMath.PercentChange(current.GrossProfit, previous.GrossProfit),
                Expenses = ReportMath.PercentChange(current.Expenses, previous.Expenses),
                NetProfit = ReportMath.PercentChange(current.NetProfit, previous.NetProfit)
            },
            HasEstimatedCost = estimated,
            StoreExpensesOnly = storeId is not null
        };
    }

    private async Task<(ProfitTotalsDto, bool)> TotalsAsync(DateTime from, DateTime to, Guid? storeId, TimeZoneInfo zone, CancellationToken ct)
    {
        var (sales, estimated, _, _) = await _sales.ComputeAsync(from, to, storeId, ct);

        // [from, to) are local midnights as UTC instants: the expense days are [first, afterLast).
        var first = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(from, zone));
        var afterLast = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(to, zone));
        var expenses = _expenses.Query().Where(e => e.Date >= first && e.Date < afterLast);
        // One store: only its own expenses (business-wide ones are not split between stores).
        if (storeId is { } store) expenses = expenses.Where(e => e.StoreId == store);

        var byCategory = await expenses
            .GroupBy(e => e.Category)
            .Select(g => new ExpenseCategoryTotalDto { Category = g.Key, Amount = g.Sum(e => e.Amount) })
            .OrderByDescending(x => x.Amount).ThenBy(x => x.Category)
            .ToListAsync(ct);
        var expenseTotal = byCategory.Sum(c => c.Amount);
        // The profit report needs reports.profit, whose roles all see cost, so these are always filled.
        var costOfGoods = sales.CostOfGoods.GetValueOrDefault();
        var grossProfit = sales.GrossProfit.GetValueOrDefault();
        var netProfit = grossProfit - expenseTotal;

        return (new ProfitTotalsDto
        {
            Discounts = sales.Discounts,
            NetSales = sales.NetSales,
            CostOfGoods = costOfGoods,
            GrossProfit = grossProfit,
            GrossMarginPercent = sales.MarginPercent,
            Expenses = expenseTotal,
            ExpensesByCategory = byCategory,
            NetProfit = netProfit,
            NetMarginPercent = ReportMath.MarginPercent(netProfit, sales.NetSales)
        }, estimated);
    }
}
