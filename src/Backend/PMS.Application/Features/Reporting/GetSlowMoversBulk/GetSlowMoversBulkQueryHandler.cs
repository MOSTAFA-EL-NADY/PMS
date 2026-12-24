using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetSlowMoversBulk;

public class GetSlowMoversBulkQueryHandler : IRequestHandler<GetSlowMoversBulkQuery, CursorPage<SlowMoverDto>>
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<SalesOrderLine> _saleLines;
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly ICurrentUserPermissions _permissions;

    public GetSlowMoversBulkQueryHandler(
        IGenericRepository<InventoryStock> stock, IGenericRepository<SalesOrderLine> saleLines,
        IGenericRepository<SalesOrder> orders,
        IGenericRepository<ProductVariant> variants, ICurrentUserPermissions permissions)
    {
        _stock = stock; _saleLines = saleLines; _orders = orders; _variants = variants; _permissions = permissions;
    }

    public async Task<CursorPage<SlowMoverDto>> Handle(GetSlowMoversBulkQuery request, CancellationToken ct)
    {
        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        var since = DateTime.UtcNow.AddDays(-request.Days);
        var storeId = request.StoreId is { } id && id != Guid.Empty ? id : (Guid?)null;
        var sold = StockValueRows.SoldLines(_saleLines.Query(), storeId);

        return await CursorPaging.TakeAsync(
            StockValueRows.SlowMovers(_stock.Query(), _variants.Query(), sold, storeId, since).After(CursorKey.Of(request.Cursor)).MostValueFirst(),
            request, StockValueRows.KeyOf, (rows, token) => rows.ToSlowMoverRowsAsync(_variants, sold, _orders.Query(), costVisible, token), ct);
    }
}
