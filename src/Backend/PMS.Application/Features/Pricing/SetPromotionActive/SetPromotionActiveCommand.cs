using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Pricing.SetPromotionActive;

/// <summary>Switches a promotion on or off — instead of deleting it, since past sales point at it.</summary>
[RequiresPermission(Permissions.Catalog.PricingManage)]
public record SetPromotionActiveCommand(Guid Id, bool IsActive) : IRequest<PromotionDto>;
