using MediatR;
using PMS.Application.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Features.Identity.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.GetUsers;

public class GetUsersQueryHandler : IRequestHandler<GetUsersQuery, PagedResult<UserSummaryDto>>
{
    private readonly IGenericRepository<User> _users;
    private readonly ICurrentUserPermissions _actor;
    private readonly IPaginator _paginator;

    public GetUsersQueryHandler(IGenericRepository<User> users, ICurrentUserPermissions actor, IPaginator paginator)
    {
        _users = users; _actor = actor; _paginator = paginator;
    }

    public async Task<PagedResult<UserSummaryDto>> Handle(GetUsersQuery request, CancellationToken ct)
    {
        var actor = await _actor.GetAccessAsync(ct);
        var query = _users.Query();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(u => u.Username.ToLower().Contains(term) || u.Email.Contains(term));
        }
        if (ListFilters.IsSet(request.Role))
            query = query.Where(u => u.Role!.Code == request.Role);
        if (request.IsActive is { } active)
            query = query.Where(u => u.IsActive == active);

        return await _paginator.PaginateAsync(
            query.OrderBy(u => u.Username).ThenBy(u => u.Id).ToSummaries(actor.RoleCode), request, ct);
    }
}
