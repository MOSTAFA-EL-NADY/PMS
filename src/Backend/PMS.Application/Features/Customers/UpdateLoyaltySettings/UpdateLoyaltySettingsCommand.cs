using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.UpdateLoyaltySettings;

/// <summary>Saves the tenant's loyalty rules. Past points stay as they were.</summary>
public record UpdateLoyaltySettingsCommand(LoyaltySettingsDto Request) : IRequest<LoyaltySettingsDto>;
