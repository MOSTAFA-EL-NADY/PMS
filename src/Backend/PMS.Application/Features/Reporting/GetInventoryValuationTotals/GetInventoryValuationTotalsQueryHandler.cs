using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetInventoryValuationTotals;

public class GetInventoryValuationTotalsQueryHandler
    : IRequestHandler<GetInventoryValuationTotalsQuery, InventoryValuationTotalsDto>
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<ProductVariant> _variants;

    public GetInventoryValuationTotalsQueryHandler(IGenericRepository<InventoryStock> stock, IGenericRepository<ProductVariant> variants)
    {
        _stock = stock;
        _variants = variants;
    }

    public async Task<InventoryValuationTotalsDto> Handle(GetInventoryValuationTotalsQuery request, CancellationToken ct)
    {
        // Per item first (units added up, then valued once), then summed: one scan, no per-row subqueries.
        var totals = await StockValueRows.Valuation(_stock.Query(), _variants.Query(), request.StoreId)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Items = g.Count(),
                Units = g.Sum(r => r.OnHand),
                CostValue = g.Sum(r => r.CostValue),
                RetailValue = g.Sum(r => r.RetailValue)
            })
            .FirstOrDefaultAsync(ct);

        return new InventoryValuationTotalsDto
        {
            ItemCount = totals?.Items ?? 0,
            Units = totals?.Units ?? 0,
            CostValue = ReportMath.Money(totals?.CostValue ?? 0),
            RetailValue = ReportMath.Money(totals?.RetailValue ?? 0)
        };
    }
}
