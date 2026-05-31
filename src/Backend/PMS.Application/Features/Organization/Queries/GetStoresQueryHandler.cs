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
        return await _stores.Query()
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new StoreDto { Id = s.Id, Name = s.Name, IsWarehouse = s.IsWarehouse })
            .ToListAsync(ct);
    }
}
