using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Features.Identity.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Identity.SetUserActive;

public class SetUserActiveCommandHandler : IRequestHandler<SetUserActiveCommand, UserSummaryDto>
{
    private readonly ILogger<SetUserActiveCommandHandler> _logger;
    private readonly IGenericRepository<User> _users;
    private readonly ICurrentUserPermissions _actor;
    private readonly IUnitOfWork _uow;

    public SetUserActiveCommandHandler(IGenericRepository<User> users, ICurrentUserPermissions actor, IUnitOfWork uow, ILogger<SetUserActiveCommandHandler> logger)
    {
        _users = users; _actor = actor; _uow = uow; _logger = logger;
    }

    public async Task<UserSummaryDto> Handle(SetUserActiveCommand request, CancellationToken ct)
    {
        var actor = await _actor.GetAccessAsync(ct);
        var user = await _users.QueryTracked().Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == request.Id, ct)
                   ?? throw new NotFoundException(ErrorCodes.User.NotFound, "User not found.");

        UserAccounts.EnsureMayManage(actor, user.Role!.Code);
        if (user.IsActive && !request.IsActive)
        {
            if (user.Id == actor.UserId)
                throw new BusinessRuleException(ErrorCodes.User.CannotDisableSelf, "You can't disable your own account.");
            if (user.Role.Code == RoleCodes.Admin)
                await _users.Query().EnsureAnotherActiveAdminAsync(user.Id, ct);
        }

        var changed = user.IsActive != request.IsActive;
        user.IsActive = request.IsActive;
        await _uow.SaveChangesAsync(ct);
        if (changed)
            _logger.LogInformation("User {ActorId} {Action} user {UserId}", actor.UserId, request.IsActive ? "enabled" : "disabled", user.Id);
        return await _users.Query().SummaryAsync(user.Id, actor.RoleCode, ct);
    }
}
