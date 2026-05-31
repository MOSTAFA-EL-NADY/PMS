using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Queries;

public class GetProductByIdQueryHandler : IRequestHandler<GetProductByIdQuery, ProductDetailDto?>
{
    private readonly IGenericRepository<Product> _products;

    public GetProductByIdQueryHandler(IGenericRepository<Product> products) => _products = products;

    public async Task<ProductDetailDto?> Handle(GetProductByIdQuery request, CancellationToken ct)
    {
        var row = await _products.Query()
            .Where(p => p.Id == request.Id)
            .Select(p => new
            {
                p.Id, p.Name, p.Description, p.CategoryId,
                Category = p.Category!.Name, p.BaseCost, p.BasePrice, p.Status,
                Variants = p.Variants.Select(v => new
                {
                    v.Id, v.Sku, v.Barcode, v.CostPrice, v.SellingPrice, v.IsPrimary, v.IsActive,
                    Attrs = v.AttributeMap.Select(m => new { m.Value!.Attribute!.Key, m.Value!.ValueName }).ToList()
                }).ToList()
            })
            .FirstOrDefaultAsync(ct);

        if (row is null) return null;

        return new ProductDetailDto
        {
            Id = row.Id,
            Name = row.Name,
            Description = row.Description,
            CategoryId = row.CategoryId,
            Category = row.Category,
            BaseCost = row.BaseCost,
            BasePrice = row.BasePrice,
            Status = row.Status == ProductStatus.Active ? "active" : "draft",
            Variants = row.Variants.Select(v => new ProductVariantDto
            {
                Id = v.Id,
                Sku = v.Sku,
                Barcode = v.Barcode,
                CostPrice = v.CostPrice,
                SellingPrice = v.SellingPrice,
                IsPrimary = v.IsPrimary,
                IsActive = v.IsActive,
                AttributeValues = v.Attrs.GroupBy(a => a.Key).ToDictionary(g => g.Key, g => g.First().ValueName)
            }).ToList()
        };
    }
}
