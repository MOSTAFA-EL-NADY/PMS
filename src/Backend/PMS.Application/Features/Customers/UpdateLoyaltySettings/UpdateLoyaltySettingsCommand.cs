using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Customers.UpdateLoyaltySettings;

/// <summary>Saves the tenant's loyalty rules. Past points stay as they were.</summary>
[RequiresPermission(Permissions.Admin.SettingsManage)]
public record UpdateLoyaltySettingsCommand(LoyaltySettingsDto Request) : IRequest<LoyaltySettingsDto>;
