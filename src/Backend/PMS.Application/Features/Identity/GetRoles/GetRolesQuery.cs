using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Identity.GetRoles;

/// <summary>The roles and what each may do, so the user dialog can show what a role grants.</summary>
[RequiresPermission(Permissions.Admin.UsersManage)]
public record GetRolesQuery(int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize)
    : IRequest<PagedResult<RoleDto>>, IPagedQuery;
