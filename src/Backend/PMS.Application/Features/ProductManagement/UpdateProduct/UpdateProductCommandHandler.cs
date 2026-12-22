using PMS.Application.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.ProductManagement.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.ProductManagement.UpdateProduct;

public class UpdateProductCommandHandler : IRequestHandler<UpdateProductCommand, bool>
{
    private readonly IGenericRepository<Product> _products;
    private readonly IGenericRepository<Category> _categories;
    private readonly ProductVariantSynchronizer _variantSync;
    private readonly IUnitOfWork _uow;

    public UpdateProductCommandHandler(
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

    public async Task<bool> Handle(UpdateProductCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var product = await _products.QueryTracked().FirstOrDefaultAsync(p => p.Id == request.Id, ct);
        if (product is null) return false;

        var category = await _categories.Query().FirstOrDefaultAsync(c => c.Name == r.Category, ct)
            ?? throw new BusinessRuleException(ErrorCodes.Category.NotFound,
                $"Category '{r.Category}' not found.", ("category", r.Category));

        product.Name = r.Name.Trim();
        product.Description = r.Description;
        product.CategoryId = category.Id;
        product.BaseCost = r.Cost;
        product.BasePrice = r.Price;
        product.Status = r.Status.Equals("draft", StringComparison.OrdinalIgnoreCase) ? ProductStatus.Draft : ProductStatus.Active;

        var variants = await _variantSync.NormalizeAsync(product.Id, r, ct);
        await _variantSync.SyncAsync(product.Id, category.Id, variants, ct);

        _products.Update(product);
        // Another save may have taken a SKU or barcode since the check: name it (B13).
        await _uow.SaveCheckingAsync(() => _variantSync.EnsureSkusAndBarcodesAreFreeAsync(product.Id, variants, ct), ct);
        return true;
    }
}
