using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.ProductManagement.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.ProductManagement.CreateProduct;

public class CreateProductCommandHandler : IRequestHandler<CreateProductCommand, Guid>
{
    private readonly IGenericRepository<Product> _products;
    private readonly IGenericRepository<Category> _categories;
    private readonly ProductVariantSynchronizer _variantSync;
    private readonly IUnitOfWork _uow;

    public CreateProductCommandHandler(
        IGenericRepository<Product> products,
        IGenericRepository<Category> categories,
        ProductVariantSynchronizer variantSync,
        IUnitOfWork uow)
    {
        _products = products;
        _categories = categories;
        _variantSync = variantSync;
        _uow = uow;
    }

    public async Task<Guid> Handle(CreateProductCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var category = await _categories.Query().FirstOrDefaultAsync(c => c.Name == r.Category, ct)
            ?? throw new BusinessRuleException(ErrorCodes.Category.NotFound,
                $"Category '{r.Category}' not found.", ("category", r.Category));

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

        var variants = await _variantSync.NormalizeAsync(product.Id, r, ct);
        await _variantSync.SyncAsync(product.Id, category.Id, variants, ct);

        await _uow.SaveChangesAsync(ct);
        return product.Id;
    }
}
