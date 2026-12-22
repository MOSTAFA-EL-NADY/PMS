using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.GetStoreTotals;

public class GetStoreTotalsQueryHandler : IRequestHandler<GetStoreTotalsQuery, StoreTotalsDto>
{
    private readonly IGenericRepository<Store> _stores;

    public GetStoreTotalsQueryHandler(IGenericRepository<Store> stores) => _stores = stores;

    public async Task<StoreTotalsDto> Handle(GetStoreTotalsQuery request, CancellationToken ct)
    {
        // One grouped query: the tenant filter keeps it to this business.
        var totals = await _stores.Query()
            .GroupBy(_ => 1)
            .Select(g => new StoreTotalsDto
            {
                Total = g.Count(),
                Active = g.Count(s => s.IsActive),
                ActiveWarehouses = g.Count(s => s.IsActive && s.IsWarehouse),
            })
            .FirstOrDefaultAsync(ct);
        return totals ?? new StoreTotalsDto();
    }
}
