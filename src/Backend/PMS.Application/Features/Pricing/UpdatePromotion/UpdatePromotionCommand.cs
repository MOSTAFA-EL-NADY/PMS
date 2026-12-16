using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Pricing.UpdatePromotion;

/// <summary>Edits a promotion. Sales it already discounted keep their discount (names and amounts are snapshots).</summary>
public record UpdatePromotionCommand(Guid Id, SavePromotionRequest Request) : IRequest<PromotionDto>;
