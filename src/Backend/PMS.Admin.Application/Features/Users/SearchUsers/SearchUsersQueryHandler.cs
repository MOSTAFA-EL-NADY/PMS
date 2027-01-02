using MediatR;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Common.Tenants;
using PMS.Admin.Application.Features.Users.Common;
using PMS.Application.Common.Identity;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Users.SearchUsers;

public sealed class SearchUsersQueryHandler : IRequestHandler<SearchUsersQuery, PagedResult<UserSearchResultDto>>
{
    private readonly IGenericRepository<User> _users;
    private readonly IPaginator _paginator;

    public SearchUsersQueryHandler(IGenericRepository<User> users, IPaginator paginator)
    {
        _users = users; _paginator = paginator;
    }

    public Task<PagedResult<UserSearchResultDto>> Handle(SearchUsersQuery request, CancellationToken ct)
    {
        // Emails are stored normalized, so the search is too.
        var term = UserEmails.Normalize(request.Email);
        return _paginator.PaginateAsync(
            _users.Query().AcrossTenants()
                .Where(u => u.Email.Contains(term))
                .OrderBy(u => u.Email).ThenBy(u => u.Id)
                .Select(u => new UserSearchResultDto(u.Id, u.Username, u.Email, u.Role!.Code, u.IsActive,
                    u.TenantID, u.Tenant!.Name, u.Tenant.IsActive ? TenantStates.Active : TenantStates.Suspended)),
            request, ct);
    }
}
