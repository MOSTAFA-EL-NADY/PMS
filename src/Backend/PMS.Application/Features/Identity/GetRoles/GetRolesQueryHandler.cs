using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Identity.GetRoles;

public class GetRolesQueryHandler : IRequestHandler<GetRolesQuery, PagedResult<RoleDto>>
{
    private readonly IGenericRepository<Role> _roles;
    private readonly ICurrentUserPermissions _actor;
    private readonly IPaginator _paginator;

    public GetRolesQueryHandler(IGenericRepository<Role> roles, ICurrentUserPermissions actor, IPaginator paginator)
    {
        _roles = roles; _actor = actor; _paginator = paginator;
    }

    public async Task<PagedResult<RoleDto>> Handle(GetRolesQuery request, CancellationToken ct)
    {
        var actor = await _actor.GetAccessAsync(ct);
        var isAdmin = actor.RoleCode == RoleCodes.Admin;

        // Admin, Manager, Cashier: most to least access.
        var roles = _roles.Query()
            .OrderBy(r => r.Code == RoleCodes.Admin ? 0 : r.Code == RoleCodes.Manager ? 1 : r.Code == RoleCodes.Cashier ? 2 : 3)
            .ThenBy(r => r.Code)
            .Select(r => new RoleDto
            {
                Id = r.Id,
                Code = r.Code,
                Permissions = r.Permissions.Select(p => p.PermissionKey).OrderBy(k => k).ToList(),
                Assignable = isAdmin || r.Code == RoleCodes.Cashier,
            });

        return await _paginator.PaginateAsync(roles, request, ct);
    }
}
