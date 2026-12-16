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

namespace PMS.Application.Features.Pricing.GetPromotionTotals;

public class GetPromotionTotalsQueryHandler : IRequestHandler<GetPromotionTotalsQuery, PromotionTotalsDto>
{
    private readonly IGenericRepository<Promotion> _promotions;

    public GetPromotionTotalsQueryHandler(IGenericRepository<Promotion> promotions) => _promotions = promotions;

    public async Task<PromotionTotalsDto> Handle(GetPromotionTotalsQuery request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var all = _promotions.Query();
        return new PromotionTotalsDto
        {
            Active = await all.InStatus(PromotionStatusCodes.Active, now).CountAsync(ct),
            Scheduled = await all.InStatus(PromotionStatusCodes.Scheduled, now).CountAsync(ct),
            Expired = await all.InStatus(PromotionStatusCodes.Expired, now).CountAsync(ct),
            Inactive = await all.InStatus(PromotionStatusCodes.Inactive, now).CountAsync(ct)
        };
    }
}
