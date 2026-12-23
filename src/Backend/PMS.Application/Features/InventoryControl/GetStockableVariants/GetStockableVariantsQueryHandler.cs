using PMS.Application.Common;
using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.GetStockableVariants;

public class GetStockableVariantsQueryHandler
    : IRequestHandler<GetStockableVariantsQuery, PagedResult<StockableVariantDto>>
{
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IPaginator _paginator;

    public GetStockableVariantsQueryHandler(IGenericRepository<ProductVariant> variants, IPaginator paginator)
    {
        _variants = variants;
        _paginator = paginator;
    }

    public Task<PagedResult<StockableVariantDto>> Handle(GetStockableVariantsQuery request, CancellationToken ct)
    {
        var variants = _variants.Query()
            .Where(v => v.IsActive && !v.Stocks.Any(s => s.StoreId == request.StoreId))
            .MatchingSearch(_variants.Query(), request.Search, includeBarcode: true)
            .OrderBy(v => v.Product!.Name)
            .ThenBy(v => v.Sku)
            .Select(v => new StockableVariantDto
            {
                VariantId = v.Id,
                ProductName = v.Product!.Name,
                Sku = v.Sku
            });

        return _paginator.PaginateAsync(variants, request, ct);
    }
}
