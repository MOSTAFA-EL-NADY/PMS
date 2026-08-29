using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Queries;

/// <summary>
/// Lists ACTIVE VARIANTS, one row each — a four-size product returns four rows. Paging and
/// totals are therefore over variants, not products.
///
/// The previous product-oriented version had to aggregate, and every aggregate misrepresented
/// something: it showed one variant's SKU beside the product's default price, and one variant's
/// attributes as if they described the whole product.
/// </summary>
public class GetProductsQueryHandler : IRequestHandler<GetProductsQuery, PagedResult<ProductListItemDto>>
{
    private readonly IGenericRepository<ProductVariant> _variants;

    public GetProductsQueryHandler(IGenericRepository<ProductVariant> variants) => _variants = variants;

    public async Task<PagedResult<ProductListItemDto>> Handle(GetProductsQuery request, CancellationToken ct)
    {
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = request.PageSize is < 1 or > 200 ? 50 : request.PageSize;

        // Deactivated variants are the "deleted" state and never appear in the catalog.
        var query = _variants.Query().Where(v => v.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(v =>
                v.Product!.Name.ToLower().Contains(term) ||
                v.Sku.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(request.Category) && request.Category != "All")
            query = query.Where(v => v.Product!.Category!.Name == request.Category);

        if (!string.IsNullOrWhiteSpace(request.Status) && request.Status != "All")
        {
            var status = request.Status.Equals("draft", StringComparison.OrdinalIgnoreCase)
                ? ProductStatus.Draft : ProductStatus.Active;
            query = query.Where(v => v.Product!.Status == status);
        }

        var totalCount = await query.CountAsync(ct);

        var rows = await query
            // Keep a product's variants together, its default first.
            .OrderBy(v => v.Product!.Name)
            .ThenByDescending(v => v.IsPrimary)
            .ThenBy(v => v.Sku)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(v => new
            {
                ProductId = v.ProductId,
                VariantId = v.Id,
                Name = v.Product!.Name,
                v.Sku,
                v.Barcode,
                Category = v.Product!.Category!.Name,
                v.SellingPrice,
                v.CostPrice,
                v.IsPrimary,
                Status = v.Product!.Status,
                VariantCount = v.Product!.Variants.Count(s => s.IsActive),
                // Ordered by attribute Label, matching GetCategoriesQueryHandler — otherwise each
                // variant's badges come back in whatever order the join happened to produce.
                Attrs = v.AttributeMap
                    .OrderBy(m => m.Value!.Attribute!.Label)
                    .Select(m => new { Key = m.Value!.Attribute!.Key, m.Value!.ValueName }).ToList(),
                Stock = v.Stocks.Sum(s => (int?)s.QuantityOnHand),
                ImageUrl = v.Product!.Media.Where(m => m.IsPrimary).Select(m => m.Url).FirstOrDefault()
            })
            .ToListAsync(ct);

        var items = rows.Select(r => new ProductListItemDto
        {
            Id = r.ProductId,
            VariantId = r.VariantId,
            Name = r.Name,
            Sku = r.Sku,
            Barcode = r.Barcode,
            Category = r.Category,
            Price = r.SellingPrice,
            Cost = r.CostPrice,
            IsPrimary = r.IsPrimary,
            VariantCount = r.VariantCount,
            Status = r.Status == ProductStatus.Active ? "active" : "draft",
            AttributeValues = r.Attrs
                .GroupBy(a => a.Key)
                .ToDictionary(g => g.Key, g => g.First().ValueName),
            Stock = r.Stock,
            ImageUrl = r.ImageUrl
        }).ToList();

        return new PagedResult<ProductListItemDto>(items, page, pageSize, totalCount);
    }
}
