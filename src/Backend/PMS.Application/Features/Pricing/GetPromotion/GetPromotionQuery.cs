using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Pricing.GetPromotion;

/// <summary>One promotion, or null when the tenant has none with that id.</summary>
[RequiresPermission(Permissions.Catalog.PricingManage)]
public record GetPromotionQuery(Guid Id) : IRequest<PromotionDto?>;
