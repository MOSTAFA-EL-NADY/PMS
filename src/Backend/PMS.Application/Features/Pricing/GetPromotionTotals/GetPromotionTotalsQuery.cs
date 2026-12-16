using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Pricing.GetPromotionTotals;

/// <summary>How many promotions are in each status right now.</summary>
public record GetPromotionTotalsQuery : IRequest<PromotionTotalsDto>;
