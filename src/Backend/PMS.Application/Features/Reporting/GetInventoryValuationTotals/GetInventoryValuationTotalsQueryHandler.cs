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

    public GetInventoryValuationTotalsQueryHandler(IGenericRepository<InventoryStock> stock) => _stock = stock;

    public async Task<InventoryValuationTotalsDto> Handle(GetInventoryValuationTotalsQuery request, CancellationToken ct)
    {
        var stock = _stock.Query().InStock(request.StoreId);
        var totals = await stock
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Units = g.Sum(s => s.OnHand),
                CostValue = g.Sum(s => s.CostValue),
                RetailValue = g.Sum(s => s.RetailValue)
            })
            .FirstOrDefaultAsync(ct);

        return new InventoryValuationTotalsDto
        {
            ItemCount = await stock.Select(s => s.VariantId).Distinct().CountAsync(ct),
            Units = totals?.Units ?? 0,
            CostValue = ReportMath.Money(totals?.CostValue ?? 0),
            RetailValue = ReportMath.Money(totals?.RetailValue ?? 0)
        };
    }
}
