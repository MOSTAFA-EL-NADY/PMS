using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Queries;

public class GetProductMediaQueryHandler : IRequestHandler<GetProductMediaQuery, List<ProductMediaDto>>
{
    private readonly IGenericRepository<ProductMedia> _media;

    public GetProductMediaQueryHandler(IGenericRepository<ProductMedia> media) => _media = media;

    public async Task<List<ProductMediaDto>> Handle(GetProductMediaQuery request, CancellationToken ct)
    {
        return await _media.Query()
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
            })
            .ToListAsync(ct);
    }
}
