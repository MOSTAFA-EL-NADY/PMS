using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Pricing.UpdatePromotion;

/// <summary>Edits a promotion. Sales it already discounted keep their discount (names and amounts are snapshots).</summary>
[RequiresPermission(Permissions.Catalog.PricingManage)]
public record UpdatePromotionCommand(Guid Id, SavePromotionRequest Request) : IRequest<PromotionDto>;
