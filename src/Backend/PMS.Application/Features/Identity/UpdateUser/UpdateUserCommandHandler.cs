using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Features.Identity.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Identity.UpdateUser;

public class UpdateUserCommandHandler : IRequestHandler<UpdateUserCommand, UserSummaryDto>
{
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<Role> _roles;
    private readonly IGenericRepository<Store> _stores;
    private readonly ICurrentUserPermissions _actor;
    private readonly IUnitOfWork _uow;

    public UpdateUserCommandHandler(
        IGenericRepository<User> users, IGenericRepository<Role> roles, IGenericRepository<Store> stores,
        ICurrentUserPermissions actor, IUnitOfWork uow)
    {
        _users = users; _roles = roles; _stores = stores; _actor = actor; _uow = uow;
    }

    public async Task<UserSummaryDto> Handle(UpdateUserCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var actor = await _actor.GetAccessAsync(ct);
        var user = await _users.QueryTracked().Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == request.Id, ct)
                   ?? throw new NotFoundException(ErrorCodes.User.NotFound, "User not found.");

        var currentRole = user.Role!.Code;
        UserAccounts.EnsureMayManage(actor, currentRole);
        UserAccounts.EnsureMayManage(actor, r.Role);

        if (r.Role != currentRole)
        {
            if (currentRole == RoleCodes.Admin && user.IsActive)
                await _users.Query().EnsureAnotherActiveAdminAsync(user.Id, ct);
            user.RoleId = (await _roles.Query().RoleAsync(r.Role, ct)).Id;
        }

        // A branch that was closed since stays on the user until someone picks another one.
        if (r.StoreId is { } storeId && storeId != user.StoreId)
            await _stores.Query().EnsureActiveStoreAsync(storeId, ct);

        user.Username = r.Username.Trim();
        user.StoreId = r.StoreId;
        user.PreferredLanguage = r.PreferredLanguage.Trim().ToLowerInvariant();
        await _uow.SaveChangesAsync(ct);

        return await _users.Query().SummaryAsync(user.Id, actor.RoleCode, ct);
    }
}
