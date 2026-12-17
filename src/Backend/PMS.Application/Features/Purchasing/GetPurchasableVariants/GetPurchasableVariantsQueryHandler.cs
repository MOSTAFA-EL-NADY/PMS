using MediatR;
using PMS.Application.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.GetPurchasableVariants;

public class GetPurchasableVariantsQueryHandler : IRequestHandler<GetPurchasableVariantsQuery, PagedResult<PurchasableVariantDto>>
{
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IPaginator _paginator;

    public GetPurchasableVariantsQueryHandler(IGenericRepository<ProductVariant> variants, IPaginator paginator)
    {
        _variants = variants; _paginator = paginator;
    }

    public Task<PagedResult<PurchasableVariantDto>> Handle(GetPurchasableVariantsQuery request, CancellationToken ct)
    {
        var all = _variants.Query();
        var variants = all
            .Where(v => v.IsActive)
            .MatchingSearch(all, request.Search, includeBarcode: true)
            .OrderBy(v => v.Product!.Name).ThenBy(v => v.Sku)
            .Select(v => new PurchasableVariantDto
            {
                VariantId = v.Id,
                ProductName = v.Product!.Name,
                Sku = v.Sku,
                Barcode = v.Barcode,
                CostPrice = v.CostPrice,
                SellingPrice = v.SellingPrice
            });

        return _paginator.PaginateAsync(variants, request, ct);
    }
}
