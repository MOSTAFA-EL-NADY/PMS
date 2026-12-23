using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetInventoryValuation;

public class GetInventoryValuationQueryHandler
    : IRequestHandler<GetInventoryValuationQuery, PagedResult<InventoryValuationRowDto>>
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IPaginator _paginator;

    public GetInventoryValuationQueryHandler(
        IGenericRepository<InventoryStock> stock, IGenericRepository<ProductVariant> variants, IPaginator paginator)
    {
        _stock = stock; _variants = variants; _paginator = paginator;
    }

    public Task<PagedResult<InventoryValuationRowDto>> Handle(GetInventoryValuationQuery request, CancellationToken ct)
        => _paginator.PaginateAsync(StockValueRows.Valuation(_stock.Query(), _variants.Query(), request.StoreId).MostValueFirst(), request,
            async (page, token) => await (await page.ToListAsync(token)).ToValuationRowsAsync(_variants, token), ct);
}
