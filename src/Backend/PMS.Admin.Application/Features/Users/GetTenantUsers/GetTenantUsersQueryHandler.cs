using MediatR;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Admin.Application.Features.Users.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Users.GetTenantUsers;

public sealed class GetTenantUsersQueryHandler : IRequestHandler<GetTenantUsersQuery, PagedResult<TenantUserDto>>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<User> _users;
    private readonly IPaginator _paginator;

    public GetTenantUsersQueryHandler(IGenericRepository<Tenant> tenants, IGenericRepository<User> users, IPaginator paginator)
    {
        _tenants = tenants; _users = users; _paginator = paginator;
    }

    public async Task<PagedResult<TenantUserDto>> Handle(GetTenantUsersQuery request, CancellationToken ct)
    {
        await _tenants.Query().EnsureExistsAsync(request.TenantId, ct);
        var users = _users.Query().AcrossTenants().Where(u => u.TenantID == request.TenantId);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            users = users.Where(u => u.Username.ToLower().Contains(term) || u.Email.Contains(term));
        }
        return await _paginator.PaginateAsync(users.OrderBy(u => u.Username).ThenBy(u => u.Id).ToTenantUsers(), request, ct);
    }
}
