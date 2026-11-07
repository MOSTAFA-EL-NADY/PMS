using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Purchasing.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.GetSuppliers;

public class GetSuppliersQueryHandler : IRequestHandler<GetSuppliersQuery, PagedResult<SupplierDto>>
{
    private readonly IGenericRepository<Supplier> _suppliers;
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IPaginator _paginator;

    public GetSuppliersQueryHandler(IGenericRepository<Supplier> suppliers, IGenericRepository<PurchaseOrder> orders, IPaginator paginator)
    {
        _suppliers = suppliers; _orders = orders; _paginator = paginator;
    }

    public Task<PagedResult<SupplierDto>> Handle(GetSuppliersQuery request, CancellationToken ct)
    {
        var query = _suppliers.Query();
        if (request.IsActive is { } active)
            query = query.Where(s => s.IsActive == active);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(s => s.Name.ToLower().Contains(term)
                || (s.ContactName != null && s.ContactName.ToLower().Contains(term))
                || (s.Email != null && s.Email.ToLower().Contains(term))
                || (s.Phone != null && s.Phone.Contains(term)));
        }

        if (request.OwedOnly)
            query = query.WhereOwed(_orders.Query());

        return _paginator.PaginateAsync(query.OrderBy(s => s.Name).ThenBy(s => s.Id).ToDtos(_orders.Query()), request, ct);
    }
}
