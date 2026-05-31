using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.Queries;

public class GetStockableVariantsQueryHandler : IRequestHandler<GetStockableVariantsQuery, List<StockableVariantDto>>
{
    private readonly IGenericRepository<ProductVariant> _variants;

    public GetStockableVariantsQueryHandler(IGenericRepository<ProductVariant> variants) => _variants = variants;

    public async Task<List<StockableVariantDto>> Handle(GetStockableVariantsQuery request, CancellationToken ct)
    {
        return await _variants.Query()
            .Where(v => v.IsActive && !v.Stocks.Any(s => s.StoreId == request.StoreId))
            .OrderBy(v => v.Product!.Name)
            .Select(v => new StockableVariantDto
            {
                VariantId = v.Id,
                ProductName = v.Product!.Name,
                Sku = v.Sku
            })
            .ToListAsync(ct);
    }
}
