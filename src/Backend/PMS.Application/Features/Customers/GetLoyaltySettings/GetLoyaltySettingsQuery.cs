using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.GetLoyaltySettings;

/// <summary>The tenant's loyalty rules (the defaults, switched off, until first saved).</summary>
[AnyAuthenticatedUser]
public record GetLoyaltySettingsQuery : IRequest<LoyaltySettingsDto>;
