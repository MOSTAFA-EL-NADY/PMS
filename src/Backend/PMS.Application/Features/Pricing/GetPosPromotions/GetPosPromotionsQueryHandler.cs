using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Pricing;
using PMS.Application.Features.Pricing.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Pricing.GetPosPromotions;

public class GetPosPromotionsQueryHandler : IRequestHandler<GetPosPromotionsQuery, PagedResult<PosPromotionDto>>
{
    private readonly IGenericRepository<Promotion> _promotions;
    private readonly IPaginator _paginator;

    public GetPosPromotionsQueryHandler(IGenericRepository<Promotion> promotions, IPaginator paginator)
    {
        _promotions = promotions; _paginator = paginator;
    }

    public Task<PagedResult<PosPromotionDto>> Handle(GetPosPromotionsQuery request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var live = _promotions.Query()
            .Where(p => p.IsActive && (p.EndsAt == null || p.EndsAt > now))
            .OrderBy(p => p.Id);

        return _paginator.PaginateAsync(live, request, async (page, token) =>
            (await page.Select(p => new
            {
                p.Id, p.Name, p.Type, p.Value, p.BuyQuantity, p.GetQuantity, p.Scope, p.StartsAt, p.EndsAt,
                Categories = p.Targets.Where(t => t.CategoryId != null).Select(t => t.CategoryId!.Value).ToList(),
                Products = p.Targets.Where(t => t.ProductId != null).Select(t => t.ProductId!.Value).ToList()
            }).ToListAsync(token))
            .Select(p => new PosPromotionDto
            {
                Id = p.Id, Name = p.Name, Type = PricingCodes.ToCode(p.Type), Value = p.Value,
                BuyQuantity = p.BuyQuantity, GetQuantity = p.GetQuantity, Scope = PricingCodes.ToCode(p.Scope),
                CategoryIds = p.Categories, ProductIds = p.Products, StartsAt = p.StartsAt, EndsAt = p.EndsAt
            }).ToList(), ct);
    }
}
