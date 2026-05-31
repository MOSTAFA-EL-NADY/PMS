using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;

namespace PMS.Application.Features.ProductManagement.Commands;

public class CreateProductCommandHandler : IRequestHandler<CreateProductCommand, Guid>
{
    private readonly IGenericRepository<Product> _products;
    private readonly IGenericRepository<Category> _categories;
    private readonly IGenericRepository<ProductAttribute> _attributes;
    private readonly IGenericRepository<ProductAttributeValue> _values;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<VariantAttributeMap> _maps;
    private readonly IUnitOfWork _uow;

    public CreateProductCommandHandler(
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

    public async Task<Guid> Handle(CreateProductCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var category = await _categories.Query().FirstOrDefaultAsync(c => c.Name == r.Category, ct)
            ?? throw new InvalidOperationException($"Category '{r.Category}' not found.");

        if (await _variants.Query().AnyAsync(v => v.Sku == r.Sku, ct))
            throw new InvalidOperationException($"SKU '{r.Sku}' already exists.");

        var product = new Product
        {
            Name = r.Name.Trim(),
            Description = r.Description,
            CategoryId = category.Id,
            BaseCost = r.Cost,
            BasePrice = r.Price,
            Status = r.Status.Equals("draft", StringComparison.OrdinalIgnoreCase) ? ProductStatus.Draft : ProductStatus.Active,
            IsActive = true
        };
        await _products.AddAsync(product, ct);

        var variant = new ProductVariant
        {
            ProductId = product.Id,
            Sku = r.Sku.Trim(),
            Barcode = string.IsNullOrWhiteSpace(r.Barcode) ? null : r.Barcode.Trim(),
            CostPrice = r.Cost,
            SellingPrice = r.Price,
            IsPrimary = true,
            IsActive = true
        };
        await _variants.AddAsync(variant, ct);

        await AttachAttributeValuesAsync(category.Id, variant.Id, r.AttributeValues, ct);

        await _uow.SaveChangesAsync(ct);
        return product.Id;
    }

    private async Task AttachAttributeValuesAsync(Guid categoryId, Guid variantId, Dictionary<string, string> attrs, CancellationToken ct)
    {
        foreach (var (key, raw) in attrs)
        {
            var value = raw?.Trim();
            if (string.IsNullOrEmpty(value)) continue;

            var attribute = await _attributes.Query()
                .FirstOrDefaultAsync(a => a.CategoryId == categoryId && a.Key == key, ct);
            if (attribute is null) continue; // attribute not defined for this category — skip

            var attrValue = await _values.QueryTracked()
                .FirstOrDefaultAsync(v => v.AttributeId == attribute.Id && v.ValueName == value, ct);
            if (attrValue is null)
            {
                attrValue = new ProductAttributeValue { AttributeId = attribute.Id, ValueName = value };
                await _values.AddAsync(attrValue, ct);
            }

            await _maps.AddAsync(new VariantAttributeMap { VariantId = variantId, ValueId = attrValue.Id }, ct);
        }
    }
}
