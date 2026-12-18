using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Pricing.CreatePromotion;

[RequiresPermission(Permissions.Catalog.PricingManage)]
public record CreatePromotionCommand(SavePromotionRequest Request) : IRequest<PromotionDto>;
