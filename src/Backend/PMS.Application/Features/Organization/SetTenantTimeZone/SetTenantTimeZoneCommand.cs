using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Organization.SetTenantTimeZone;

/// <summary>
/// Changes the business's main time zone. Branches keep their own zones; only new branches,
/// "all branches" reports and things with no branch follow the new one.
/// </summary>
[RequiresPermission(Permissions.Admin.SettingsManage)]
public record SetTenantTimeZoneCommand(SetTenantTimeZoneRequest Request) : IRequest<GeneralSettingsDto>;
