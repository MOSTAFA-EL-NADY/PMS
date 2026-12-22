using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetInventoryValuationBulk;

public class GetInventoryValuationBulkQueryHandler
    : IRequestHandler<GetInventoryValuationBulkQuery, CursorPage<InventoryValuationRowDto>>
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<ProductVariant> _variants;

    public GetInventoryValuationBulkQueryHandler(IGenericRepository<InventoryStock> stock, IGenericRepository<ProductVariant> variants)
    {
        _stock = stock; _variants = variants;
    }

    public Task<CursorPage<InventoryValuationRowDto>> Handle(GetInventoryValuationBulkQuery request, CancellationToken ct)
        => CursorPaging.TakeAsync(
            StockValueRows.Valuation(_stock.Query(), _variants.Query(), request.StoreId).After(CursorKey.Of(request.Cursor)).MostValueFirst(),
            request, StockValueRows.KeyOf, (rows, token) => rows.ToValuationRowsAsync(_variants, token), ct);
}
