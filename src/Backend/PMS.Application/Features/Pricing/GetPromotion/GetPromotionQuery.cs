using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Pricing.GetPromotion;

/// <summary>One promotion, or null when the tenant has none with that id.</summary>
public record GetPromotionQuery(Guid Id) : IRequest<PromotionDto?>;
