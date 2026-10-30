using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;

namespace PMS.Application.Features.ProductManagement.DeleteProductMedia;

public class DeleteProductMediaCommandHandler : IRequestHandler<DeleteProductMediaCommand, bool>
{
    private readonly IGenericRepository<ProductMedia> _media;
    private readonly IFileStorageService _storage;
    private readonly IUnitOfWork _uow;

    public DeleteProductMediaCommandHandler(
        IGenericRepository<ProductMedia> media,
        IFileStorageService storage,
        IUnitOfWork uow)
    {
        _media = media;
        _storage = storage;
        _uow = uow;
    }

    public async Task<bool> Handle(DeleteProductMediaCommand request, CancellationToken ct)
    {
        var media = await _media.QueryTracked().FirstOrDefaultAsync(m => m.Id == request.MediaId, ct);
        if (media is null) return false;

        var url = media.Url;
        var productId = media.ProductId;
        var wasPrimary = media.IsPrimary;

        _media.Remove(media);

        // A product should never be left with images but no primary one.
        if (wasPrimary && productId is not null)
        {
            var next = await _media.QueryTracked()
                .Where(m => m.ProductId == productId && m.Id != media.Id)
                .OrderBy(m => m.CreatedAt)
                .FirstOrDefaultAsync(ct);
            if (next is not null) next.IsPrimary = true;
        }

        await _uow.SaveChangesAsync(ct);

        // Only unlink the file once the row is definitely gone.
        await _storage.DeleteAsync(url, ct);
        return true;
    }
}
