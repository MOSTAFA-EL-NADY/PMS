using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;

namespace PMS.Application.Features.ProductManagement.Commands;

public class UpdateProductCommandHandler : IRequestHandler<UpdateProductCommand, bool>
{
    private readonly IGenericRepository<Product> _products;
    private readonly IGenericRepository<Category> _categories;
    private readonly IGenericRepository<ProductAttribute> _attributes;
    private readonly IGenericRepository<ProductAttributeValue> _values;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<VariantAttributeMap> _maps;
    private readonly IUnitOfWork _uow;

    public UpdateProductCommandHandler(
        IGenericRepository<Product> products,
        IGenericRepository<Category> categories,
        IGenericRepository<ProductAttribute> attributes,
        IGenericRepository<ProductAttributeValue> values,
        IGenericRepository<ProductVariant> variants,
        IGenericRepository<VariantAttributeMap> maps,
        IUnitOfWork uow)
    {
        _products = products;
        _categories = categories;
        _attributes = attributes;
        _values = values;
        _variants = variants;
        _maps = maps;
        _uow = uow;
    }

    public async Task<bool> Handle(UpdateProductCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var product = await _products.QueryTracked().FirstOrDefaultAsync(p => p.Id == request.Id, ct);
        if (product is null) return false;

        var category = await _categories.Query().FirstOrDefaultAsync(c => c.Name == r.Category, ct)
            ?? throw new InvalidOperationException($"Category '{r.Category}' not found.");

        if (await _variants.Query().AnyAsync(v => v.Sku == r.Sku && v.ProductId != product.Id, ct))
            throw new InvalidOperationException($"SKU '{r.Sku}' already exists.");

        product.Name = r.Name.Trim();
        product.Description = r.Description;
        product.CategoryId = category.Id;
        product.BaseCost = r.Cost;
        product.BasePrice = r.Price;
        product.Status = r.Status.Equals("draft", StringComparison.OrdinalIgnoreCase) ? ProductStatus.Draft : ProductStatus.Active;

        var variant = await _variants.QueryTracked()
            .Where(v => v.ProductId == product.Id)
            .OrderByDescending(v => v.IsPrimary)
            .FirstOrDefaultAsync(ct);

        if (variant is null)
        {
            variant = new ProductVariant { ProductId = product.Id, IsPrimary = true, IsActive = true };
            await _variants.AddAsync(variant, ct);
        }

        variant.Sku = r.Sku.Trim();
        variant.Barcode = string.IsNullOrWhiteSpace(r.Barcode) ? null : r.Barcode.Trim();
        variant.CostPrice = r.Cost;
        variant.SellingPrice = r.Price;

        // Rebuild attribute map for the primary variant.
        var existing = await _maps.QueryTracked().Where(m => m.VariantId == variant.Id).ToListAsync(ct);
        foreach (var m in existing) _maps.Remove(m);

        foreach (var (key, raw) in r.AttributeValues)
        {
            var value = raw?.Trim();
            if (string.IsNullOrEmpty(value)) continue;

            var attribute = await _attributes.Query().FirstOrDefaultAsync(a => a.CategoryId == category.Id && a.Key == key, ct);
            if (attribute is null) continue;

            var attrValue = await _values.QueryTracked().FirstOrDefaultAsync(v => v.AttributeId == attribute.Id && v.ValueName == value, ct);
            if (attrValue is null)
            {
                attrValue = new ProductAttributeValue { AttributeId = attribute.Id, ValueName = value };
                await _values.AddAsync(attrValue, ct);
            }
            await _maps.AddAsync(new VariantAttributeMap { VariantId = variant.Id, ValueId = attrValue.Id }, ct);
        }

        _products.Update(product);
        await _uow.SaveChangesAsync(ct);
        return true;
    }
}
