using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Pricing.CreatePromotion;

public record CreatePromotionCommand(SavePromotionRequest Request) : IRequest<PromotionDto>;
