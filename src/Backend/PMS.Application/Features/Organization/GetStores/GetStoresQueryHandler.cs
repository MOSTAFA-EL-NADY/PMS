using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.GetStores;

public class GetStoresQueryHandler : IRequestHandler<GetStoresQuery, PagedResult<StoreDto>>
{
    private readonly IGenericRepository<Store> _stores;
    private readonly IPaginator _paginator;

    public GetStoresQueryHandler(IGenericRepository<Store> stores, IPaginator paginator)
    {
        _stores = stores;
        _paginator = paginator;
    }

    public Task<PagedResult<StoreDto>> Handle(GetStoresQuery request, CancellationToken ct)
    {
        var query = _stores.Query();
        if (!request.IncludeInactive)
            query = query.Where(s => s.IsActive);

        var stores = query
            .OrderBy(s => s.Name)
            .Select(s => new StoreDto
            {
                Id = s.Id,
                Name = s.Name,
                Address = s.Address,
                IsWarehouse = s.IsWarehouse,
                IsActive = s.IsActive,
                TimeZone = s.TimeZone
            });

        return _paginator.PaginateAsync(stores, request, ct);
    }
}
