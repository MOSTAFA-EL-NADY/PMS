using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Common.Tenants;
using PMS.Admin.Application.Features.Users.Common;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Users.SearchUsers;

/// <summary>Users of every shop whose email contains <see cref="Email"/> (at least a few characters), by email.</summary>
[PlatformAdminOnly]
public sealed record SearchUsersQuery(string Email, int Page = Paging.FirstPage, int PageSize = AdminLimits.DefaultPageSize)
    : IRequest<PagedResult<UserSearchResultDto>>, IPagedQuery;
