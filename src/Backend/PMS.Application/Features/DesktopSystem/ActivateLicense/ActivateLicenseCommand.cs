using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Dtos;
using P = PMS.SharedKernel.Security.Permissions;

namespace PMS.Application.Features.DesktopSystem.ActivateLicense;

/// <summary>Saves the license file the seller sent, after checking its signature and that it is for this PC.</summary>
[RequiresPermission(P.Admin.SystemManage)]
[AllowedWithoutLicense]
public record ActivateLicenseCommand(ActivateLicenseRequest Request) : IRequest<LicenseStatusDto>;
