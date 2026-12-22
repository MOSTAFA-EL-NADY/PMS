using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using P = PMS.SharedKernel.Security.Permissions;

namespace PMS.Application.Features.DesktopSystem.GetLicenseStatus;

/// <summary>Settings → License: the state, this PC's activation code and the license's details.</summary>
[RequiresPermission(P.Admin.SystemManage)]
public record GetLicenseStatusQuery : IRequest<LicenseStatusDto>;
