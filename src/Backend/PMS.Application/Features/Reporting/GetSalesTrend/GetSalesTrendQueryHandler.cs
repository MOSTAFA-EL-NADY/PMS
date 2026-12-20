using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Time;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetSalesTrend;

public class GetSalesTrendQueryHandler : IRequestHandler<GetSalesTrendQuery, SalesTrendDto>
{
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<SalesReturnLine> _returnLines;
    private readonly IBusinessTimeZones _zones;

    public GetSalesTrendQueryHandler(IGenericRepository<SalesOrder> orders, IGenericRepository<SalesReturnLine> returnLines, IBusinessTimeZones zones)
    {
        _orders = orders;
        _returnLines = returnLines;
        _zones = zones;
    }

    public async Task<SalesTrendDto> Handle(GetSalesTrendQuery request, CancellationToken ct)
    {
        var from = ReportMath.AsUtc(request.From);
        var to = ReportMath.AsUtc(request.To);
        // The branch's zone (the main zone for all branches); PostgreSQL groups the days in it, so a
        // daylight-saving change is exact.
        var timeZone = await _zones.ForStoreAsync(request.StoreId, ct);
        var zone = ReportMath.Zone(timeZone);
        var sales = await _orders.Query().Sold(from, to, request.StoreId)
            .GroupBy(o => ReportDbFunctions.LocalDate(o.TransactionDateTime, timeZone))
            .Select(g => new { Date = g.Key, Count = g.Count(), Gross = g.Sum(o => o.SubTotal - o.DiscountTotal) })
            .ToDictionaryAsync(x => x.Date, ct);
        var refunds = await _returnLines.Query().ReturnedLines(from, to, request.StoreId)
            .GroupBy(l => ReportDbFunctions.LocalDate(l.Return!.ReturnDateTime, timeZone))
            .Select(g => new
            {
                Date = g.Key,
                Net = g.Sum(l => l.Quantity * (l.OriginalLine!.LineTotal - l.OriginalLine.TaxAmount) / l.OriginalLine.Quantity)
            })
            .ToDictionaryAsync(x => x.Date, x => x.Net, ct);

        var first = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(from, zone));
        var last = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(to.AddTicks(-1), zone));
        var days = new List<SalesTrendPointDto>();
        for (var day = first; day <= last; day = day.AddDays(1))
        {
            var sale = sales.GetValueOrDefault(day);
            days.Add(new SalesTrendPointDto
            {
                Date = day,
                SaleCount = sale?.Count ?? 0,
                NetSales = (sale?.Gross ?? 0) - ReportMath.Money(refunds.GetValueOrDefault(day))
            });
        }
        // The range's total as the summary has it: refunds rounded once over the range, not per day.
        var total = sales.Values.Sum(s => s.Gross) - ReportMath.Money(refunds.Values.Sum());
        return new SalesTrendDto { TimeZone = timeZone, Days = days, Total = total };
    }
}
