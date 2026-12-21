using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Organization.UpdateBusinessProfile;

/// <summary>
/// Renames the business and sets its phone (Settings → General). Both are data, typed in any
/// language; the name shows in the app bar, on receipts and on exported reports.
/// </summary>
[RequiresPermission(Permissions.Admin.SettingsManage)]
public record UpdateBusinessProfileCommand(UpdateBusinessProfileRequest Request) : IRequest<GeneralSettingsDto>;
