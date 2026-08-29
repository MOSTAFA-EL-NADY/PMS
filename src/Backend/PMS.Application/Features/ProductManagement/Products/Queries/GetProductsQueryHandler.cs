using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Queries;

public class GetProductsQueryHandler : IRequestHandler<GetProductsQuery, PagedResult<ProductListItemDto>>
{
    private readonly IGenericRepository<Product> _products;

    public GetProductsQueryHandler(IGenericRepository<Product> products) => _products = products;

    public async Task<PagedResult<ProductListItemDto>> Handle(GetProductsQuery request, CancellationToken ct)
    {
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = request.PageSize is < 1 or > 200 ? 50 : request.PageSize;

        var query = _products.Query();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(p =>
                p.Name.ToLower().Contains(term) ||
                p.Variants.Any(v => v.Sku.ToLower().Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(request.Category) && request.Category != "All")
            query = query.Where(p => p.Category!.Name == request.Category);

        if (!string.IsNullOrWhiteSpace(request.Status) && request.Status != "All")
        {
            var status = request.Status.Equals("draft", StringComparison.OrdinalIgnoreCase)
                ? ProductStatus.Draft : ProductStatus.Active;
            query = query.Where(p => p.Status == status);
        }

        var totalCount = await query.CountAsync(ct);

        var rows = await query
            .OrderBy(p => p.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new
            {
                p.Id,
                p.Name,
                Category = p.Category!.Name,
                p.BasePrice,
                p.BaseCost,
                p.Status,
                // Deactivated variants are the "deleted" state, so they shouldn't be counted or shown.
                VariantCount = p.Variants.Count(v => v.IsActive),
                Primary = p.Variants.Where(v => v.IsPrimary && v.IsActive)
                              .Select(v => new { v.Sku, v.Barcode, v.SellingPrice, v.CostPrice }).FirstOrDefault()
                          ?? p.Variants.Where(v => v.IsActive)
                              .Select(v => new { v.Sku, v.Barcode, v.SellingPrice, v.CostPrice }).FirstOrDefault(),
                PriceFrom = p.Variants.Where(v => v.IsActive).Min(v => (decimal?)v.SellingPrice),
                PriceTo = p.Variants.Where(v => v.IsActive).Max(v => (decimal?)v.SellingPrice),
                Attrs = p.Variants.Where(v => v.IsPrimary && v.IsActive).SelectMany(v => v.AttributeMap
                            .Select(m => new { Key = m.Value!.Attribute!.Key, m.Value!.ValueName }))
                        .ToList(),
                Stock = p.Variants.SelectMany(v => v.Stocks).Sum(s => (int?)s.QuantityOnHand),
                ImageUrl = p.Media.Where(m => m.IsPrimary).Select(m => m.Url).FirstOrDefault()
            })
            .ToListAsync(ct);

        var items = rows.Select(r => new ProductListItemDto
        {
            Id = r.Id,
            Name = r.Name,
            Category = r.Category,
            // Variant pricing is authoritative; BasePrice is only a default for seeding new
            // variants, so showing it here reported a price nothing actually sells at.
            Price = r.Primary?.SellingPrice ?? r.BasePrice,
            Cost = r.Primary?.CostPrice ?? r.BaseCost,
            PriceFrom = r.PriceFrom ?? r.BasePrice,
            PriceTo = r.PriceTo ?? r.BasePrice,
            Status = r.Status == ProductStatus.Active ? "active" : "draft",
            VariantCount = r.VariantCount,
            Sku = r.Primary?.Sku ?? string.Empty,
            Barcode = r.Primary?.Barcode,
            AttributeValues = r.Attrs
                .GroupBy(a => a.Key)
                .ToDictionary(g => g.Key, g => g.First().ValueName),
            Stock = r.Stock,
            ImageUrl = r.ImageUrl
        }).ToList();

        return new PagedResult<ProductListItemDto>(items, page, pageSize, totalCount);
    }
}
