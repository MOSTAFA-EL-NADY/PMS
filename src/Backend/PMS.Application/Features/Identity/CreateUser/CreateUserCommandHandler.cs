using PMS.Application.Common.Identity;
using MediatR;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Features.Identity.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.CreateUser;

public class CreateUserCommandHandler : IRequestHandler<CreateUserCommand, UserSummaryDto>
{
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<PlatformAdmin> _admins;
    private readonly IGenericRepository<Role> _roles;
    private readonly IGenericRepository<Store> _stores;
    private readonly ICurrentUserPermissions _actor;
    private readonly IPasswordHasher _hasher;
    private readonly IUnitOfWork _uow;

    public CreateUserCommandHandler(
        IGenericRepository<User> users, IGenericRepository<Role> roles, IGenericRepository<Store> stores,
        ICurrentUserPermissions actor, IPasswordHasher hasher, IUnitOfWork uow, IGenericRepository<PlatformAdmin> admins)
    {
        _users = users; _admins = admins; _roles = roles; _stores = stores; _actor = actor; _hasher = hasher; _uow = uow;
    }

    public async Task<UserSummaryDto> Handle(CreateUserCommand request, CancellationToken ct)
    {
        var r = request.Request;
        var actor = await _actor.GetAccessAsync(ct);
        UserAccounts.EnsureMayManage(actor, r.Role);

        var role = await _roles.Query().RoleAsync(r.Role, ct);
        if (r.StoreId is { } storeId)
            await _stores.Query().EnsureActiveStoreAsync(storeId, ct);

        var email = UserEmails.Normalize(r.Email);
        if (await _users.Query().IsTakenAnywhereAsync(_admins.Query(), email, ct))
            throw new BusinessRuleException(ErrorCodes.User.EmailTaken,
                "An account with this email already exists.", ("email", email));

        var user = new User
        {
            RoleId = role.Id,
            StoreId = r.StoreId,
            Username = r.Username.Trim(),
            Email = email,
            PasswordHash = _hasher.Hash(r.Password),
            PreferredLanguage = string.IsNullOrWhiteSpace(r.PreferredLanguage)
                ? SupportedLanguages.Default
                : r.PreferredLanguage.Trim().ToLowerInvariant(),
            IsActive = true,
            MustChangePassword = true,
        };
        await _users.AddAsync(user, ct);
        await _uow.SaveNewAccountAsync(_users.Query(), _admins.Query(), email, ErrorCodes.User.EmailTaken, ct, ("email", email));

        return await _users.Query().SummaryAsync(user.Id, actor.RoleCode, ct);
    }
}
