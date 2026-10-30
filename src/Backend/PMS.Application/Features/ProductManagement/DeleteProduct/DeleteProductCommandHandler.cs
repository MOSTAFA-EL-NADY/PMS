using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;

namespace PMS.Application.Features.ProductManagement.DeleteProduct;

public class DeleteProductCommandHandler : IRequestHandler<DeleteProductCommand, bool>
{
    private readonly IGenericRepository<Product> _products;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IUnitOfWork _uow;

    public DeleteProductCommandHandler(
        IGenericRepository<Product> products,
        IGenericRepository<ProductVariant> variants,
        IUnitOfWork uow)
    {
        _products = products;
        _variants = variants;
        _uow = uow;
    }

    public async Task<bool> Handle(DeleteProductCommand request, CancellationToken ct)
    {
        var product = await _products.QueryTracked().FirstOrDefaultAsync(p => p.Id == request.Id, ct);
        if (product is null) return false;

        product.IsActive = false;
        var variants = await _variants.QueryTracked().Where(v => v.ProductId == product.Id).ToListAsync(ct);
        foreach (var v in variants) v.IsActive = false;

        await _uow.SaveChangesAsync(ct);
        return true;
    }
}
