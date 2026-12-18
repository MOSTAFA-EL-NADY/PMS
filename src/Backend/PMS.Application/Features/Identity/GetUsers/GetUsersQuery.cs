using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Identity.GetUsers;

/// <summary>The organization's users, by name; search by name or email, filter by role and status.</summary>
[RequiresPermission(Permissions.Admin.UsersManage)]
public record GetUsersQuery(string? Search, string? Role, bool? IsActive, int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize)
    : IRequest<PagedResult<UserSummaryDto>>, IPagedQuery;
