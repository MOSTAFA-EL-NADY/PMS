using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.UploadProductMedia;

public class UploadProductMediaCommandHandler : IRequestHandler<UploadProductMediaCommand, ProductMediaDto>
{
    private readonly IGenericRepository<Product> _products;
    private readonly IGenericRepository<ProductMedia> _media;
    private readonly IFileStorageService _storage;
    private readonly IUnitOfWork _uow;

    public UploadProductMediaCommandHandler(
        IGenericRepository<Product> products,
        IGenericRepository<ProductMedia> media,
        IFileStorageService storage,
        IUnitOfWork uow)
    {
        _products = products;
        _media = media;
        _storage = storage;
        _uow = uow;
    }

    public async Task<ProductMediaDto> Handle(UploadProductMediaCommand request, CancellationToken ct)
    {
        // Query() carries the tenant filter, so this also proves the product belongs to the caller.
        var productExists = await _products.Query().AnyAsync(p => p.Id == request.ProductId, ct);
        if (!productExists)
            throw new NotFoundException(ErrorCodes.Product.NotFound, "Product not found.");

        var isFirst = !await _media.Query().AnyAsync(m => m.ProductId == request.ProductId, ct);

        var url = await _storage.SaveAsync(request.Content, request.FileName, "products", ct);

        var media = new ProductMedia
        {
            ProductId = request.ProductId,
            Url = url,
            MediaType = request.ContentType,
            IsPrimary = isFirst   // first image for a product becomes its thumbnail
        };
        await _media.AddAsync(media, ct);

        try
        {
            await _uow.SaveChangesAsync(ct);
        }
        catch
        {
            // Don't leave an orphaned file on disk if the row fails to persist.
            await _storage.DeleteAsync(url, CancellationToken.None);
            throw;
        }

        return new ProductMediaDto
        {
            Id = media.Id,
            ProductId = request.ProductId,
            Url = media.Url,
            IsPrimary = media.IsPrimary,
            MediaType = media.MediaType
        };
    }
}
