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
using PMS.Application.Common;

namespace PMS.Application.Features.Pricing.GetPromotions;

public class GetPromotionsQueryHandler : IRequestHandler<GetPromotionsQuery, PagedResult<PromotionDto>>
{
    private readonly IGenericRepository<Promotion> _promotions;
    private readonly IGenericRepository<SalesOrderDiscount> _discounts;
    private readonly IPaginator _paginator;

    public GetPromotionsQueryHandler(IGenericRepository<Promotion> promotions, IGenericRepository<SalesOrderDiscount> discounts, IPaginator paginator)
    {
        _promotions = promotions; _discounts = discounts; _paginator = paginator;
    }

    public Task<PagedResult<PromotionDto>> Handle(GetPromotionsQuery request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var query = _promotions.Query();
        if (ListFilters.IsSet(request.Status))
            query = query.InStatus(request.Status!, now);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(term));
        }

        var ordered = query.OrderByDescending(p => p.StartsAt).ThenBy(p => p.Id);
        return _paginator.PaginateAsync(ordered, request,
            (page, token) => page.ToDtosAsync(_discounts.Query(), now, token), ct);
    }
}
