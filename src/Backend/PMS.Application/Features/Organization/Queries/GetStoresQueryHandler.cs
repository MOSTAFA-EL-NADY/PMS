using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.Queries;

public class GetStoresQueryHandler : IRequestHandler<GetStoresQuery, List<StoreDto>>
{
    private readonly IGenericRepository<Store> _stores;

    public GetStoresQueryHandler(IGenericRepository<Store> stores) => _stores = stores;

    public async Task<List<StoreDto>> Handle(GetStoresQuery request, CancellationToken ct)
    {
        var query = _stores.Query();

        if (!request.IncludeInactive)
            query = query.Where(s => s.IsActive);

        return await query
            .OrderBy(s => s.Name)
            .Select(s => new StoreDto
            {
                Id = s.Id,
                Name = s.Name,
                Address = s.Address,
                IsWarehouse = s.IsWarehouse,
                IsActive = s.IsActive
            })
            .ToListAsync(ct);
    }
}
