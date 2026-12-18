using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Pricing.GetPromotionTotals;

/// <summary>How many promotions are in each status right now.</summary>
[RequiresPermission(Permissions.Catalog.PricingManage)]
public record GetPromotionTotalsQuery : IRequest<PromotionTotalsDto>;
