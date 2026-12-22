using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using P = PMS.SharedKernel.Security.Permissions;

namespace PMS.Application.Features.DesktopSystem.GetBackups;

/// <summary>The backups in this PC's backups folder, newest first.</summary>
[RequiresPermission(P.Admin.SystemManage)]
public record GetBackupsQuery(int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize)
    : IRequest<PagedResult<BackupDto>>, IPagedQuery;
