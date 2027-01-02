using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Common.Tenants;
using PMS.Admin.Application.Features.Users.Common;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Users.GetTenantUsers;

/// <summary>A shop's users, by name; <see cref="Search"/> matches a name or an email.</summary>
[PlatformAdminOnly]
public sealed record GetTenantUsersQuery(Guid TenantId, string? Search = null, int Page = Paging.FirstPage, int PageSize = AdminLimits.DefaultPageSize)
    : IRequest<PagedResult<TenantUserDto>>, IPagedQuery;
