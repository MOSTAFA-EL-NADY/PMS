using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.UpdatePosSettings;

/// <summary>Saves the tenant's till rules. Sales already made keep their discounts.</summary>
[RequiresPermission(Permissions.Admin.SettingsManage)]
public record UpdatePosSettingsCommand(PosSettingsDto Request) : IRequest<PosSettingsDto>;
