using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetSlowMovers;

public class GetSlowMoversQueryHandler : IRequestHandler<GetSlowMoversQuery, PagedResult<SlowMoverDto>>
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<SalesOrderLine> _saleLines;
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IPaginator _paginator;
    private readonly ICurrentUserPermissions _permissions;

    public GetSlowMoversQueryHandler(
        IGenericRepository<InventoryStock> stock, IGenericRepository<SalesOrderLine> saleLines,
        IGenericRepository<SalesOrder> orders,
        IGenericRepository<ProductVariant> variants, IPaginator paginator, ICurrentUserPermissions permissions)
    {
        _stock = stock; _saleLines = saleLines; _orders = orders; _variants = variants; _paginator = paginator;
        _permissions = permissions;
    }

    public async Task<PagedResult<SlowMoverDto>> Handle(GetSlowMoversQuery request, CancellationToken ct)
    {
        // The value tied up in each item is at cost, so it goes out only with catalog.cost.view.
        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        var since = DateTime.UtcNow.AddDays(-request.Days);
        var storeId = request.StoreId is { } id && id != Guid.Empty ? id : (Guid?)null;
        var sold = StockValueRows.SoldLines(_saleLines.Query(), storeId);

        var rows = StockValueRows.SlowMovers(_stock.Query(), _variants.Query(), sold, storeId, since).MostValueFirst();
        return await _paginator.PaginateAsync(rows, request,
            async (page, token) => await (await page.ToListAsync(token)).ToSlowMoverRowsAsync(_variants, sold, _orders.Query(), costVisible, token), ct);
    }
}
