using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Pricing.SetPromotionActive;

/// <summary>Switches a promotion on or off — instead of deleting it, since past sales point at it.</summary>
public record SetPromotionActiveCommand(Guid Id, bool IsActive) : IRequest<PromotionDto>;
