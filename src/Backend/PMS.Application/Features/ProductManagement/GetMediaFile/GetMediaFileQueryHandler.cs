using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Settings;

namespace PMS.Application.Features.ProductManagement.GetMediaFile;

public class GetMediaFileQueryHandler : IRequestHandler<GetMediaFileQuery, MediaFile>
{
    private readonly IGenericRepository<ProductMedia> _media;
    private readonly IFileStorageService _storage;
    private readonly ITenantContext _tenant;

    public GetMediaFileQueryHandler(IGenericRepository<ProductMedia> media, IFileStorageService storage, ITenantContext tenant)
    {
        _media = media;
        _storage = storage;
        _tenant = tenant;
    }

    public async Task<MediaFile> Handle(GetMediaFileQuery request, CancellationToken ct)
    {
        // Another tenant's file and a file that doesn't exist look the same — 404, never 403,
        // so the response doesn't confirm that someone else's file is there.
        if (request.TenantId != _tenant.TenantId)
            throw NotFound();

        // The row must still exist for this tenant (tenant query filter): a deleted image stops being
        // served even if unlinking its file failed, and only files the catalog knows about are readable.
        var url = StoredMedia.Url(request.Folder, request.TenantId, request.FileName);
        if (!await _media.Query().AnyAsync(m => m.Url == url, ct))
            throw NotFound();

        var content = await _storage.OpenReadAsync(url, ct) ?? throw NotFound();
        return new MediaFile(content, request.FileName);
    }

    private static NotFoundException NotFound() => new(ErrorCodes.Media.NotFound, "Media file not found.");
}
