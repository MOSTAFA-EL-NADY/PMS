using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.GetLoyaltySettings;

/// <summary>The tenant's loyalty rules (the defaults, switched off, until first saved).</summary>
public record GetLoyaltySettingsQuery : IRequest<LoyaltySettingsDto>;
