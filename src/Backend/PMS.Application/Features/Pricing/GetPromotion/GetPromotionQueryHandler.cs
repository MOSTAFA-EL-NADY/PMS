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

namespace PMS.Application.Features.Pricing.GetPromotion;

public class GetPromotionQueryHandler : IRequestHandler<GetPromotionQuery, PromotionDto?>
{
    private readonly IGenericRepository<Promotion> _promotions;
    private readonly IGenericRepository<SalesOrderDiscount> _discounts;

    public GetPromotionQueryHandler(IGenericRepository<Promotion> promotions, IGenericRepository<SalesOrderDiscount> discounts)
    {
        _promotions = promotions; _discounts = discounts;
    }

    public async Task<PromotionDto?> Handle(GetPromotionQuery request, CancellationToken ct)
        => (await _promotions.Query().Where(p => p.Id == request.Id)
            .ToDtosAsync(_discounts.Query(), DateTime.UtcNow, ct)).FirstOrDefault();
}
