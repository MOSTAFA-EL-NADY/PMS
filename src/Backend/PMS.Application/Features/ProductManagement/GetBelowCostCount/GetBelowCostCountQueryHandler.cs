using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Pricing;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.GetBelowCostCount;

public class GetBelowCostCountQueryHandler : IRequestHandler<GetBelowCostCountQuery, BelowCostCountDto>
{
    private readonly IGenericRepository<ProductVariant> _variants;

    public GetBelowCostCountQueryHandler(IGenericRepository<ProductVariant> variants) => _variants = variants;

    public async Task<BelowCostCountDto> Handle(GetBelowCostCountQuery request, CancellationToken ct)
    {
        // Same rows the products list shows (active variants), judged by the same rule as its filter.
        var count = await _variants.Query()
            .Where(v => v.IsActive)
            .Where(BelowCost.Variant)
            .CountAsync(ct);
        return new BelowCostCountDto { Count = count };
    }
}
