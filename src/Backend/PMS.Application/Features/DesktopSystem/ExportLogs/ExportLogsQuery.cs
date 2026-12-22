using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using P = PMS.SharedKernel.Security.Permissions;

namespace PMS.Application.Features.DesktopSystem.ExportLogs;

/// <summary>
/// Settings → Support: a zip of the app's log files to send to support by hand. Nothing is sent
/// anywhere by the app (owner's decision, 21 Dec). The logs hold no passwords, emails or phones.
/// </summary>
[RequiresPermission(P.Admin.SystemManage)]
public record ExportLogsQuery : IRequest<FileDownloadDto>;
