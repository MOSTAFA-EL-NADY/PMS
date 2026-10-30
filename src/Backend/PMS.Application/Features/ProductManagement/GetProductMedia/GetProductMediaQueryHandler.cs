using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.GetProductMedia;

public class GetProductMediaQueryHandler : IRequestHandler<GetProductMediaQuery, PagedResult<ProductMediaDto>>
{
    private readonly IGenericRepository<ProductMedia> _media;
    private readonly IPaginator _paginator;

    public GetProductMediaQueryHandler(IGenericRepository<ProductMedia> media, IPaginator paginator)
    {
        _media = media;
        _paginator = paginator;
    }

    public Task<PagedResult<ProductMediaDto>> Handle(GetProductMediaQuery request, CancellationToken ct)
    {
        var media = _media.Query()
            .Where(m => m.ProductId == request.ProductId)
            .OrderByDescending(m => m.IsPrimary)
            .ThenBy(m => m.CreatedAt)
            .Select(m => new ProductMediaDto
            {
                Id = m.Id,
                ProductId = m.ProductId!.Value,
                Url = m.Url,
                IsPrimary = m.IsPrimary,
                MediaType = m.MediaType
            });

        return _paginator.PaginateAsync(media, request, ct);
    }
}
