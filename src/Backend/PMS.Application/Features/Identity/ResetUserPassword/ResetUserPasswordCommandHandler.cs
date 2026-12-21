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

namespace PMS.Application.Features.Identity.ResetUserPassword;

public class ResetUserPasswordCommandHandler : IRequestHandler<ResetUserPasswordCommand, UserSummaryDto>
{
    private readonly ILogger<ResetUserPasswordCommandHandler> _logger;
    private readonly IGenericRepository<User> _users;
    private readonly ICurrentUserPermissions _actor;
    private readonly IPasswordHasher _hasher;
    private readonly IGenericRepository<PasswordResetToken> _tokens;
    private readonly IUnitOfWork _uow;

    public ResetUserPasswordCommandHandler(
        IGenericRepository<User> users, ICurrentUserPermissions actor, IPasswordHasher hasher, IGenericRepository<PasswordResetToken> tokens,
        IUnitOfWork uow, ILogger<ResetUserPasswordCommandHandler> logger)
    {
        _users = users; _actor = actor; _hasher = hasher; _tokens = tokens; _uow = uow; _logger = logger;
    }

    public async Task<UserSummaryDto> Handle(ResetUserPasswordCommand request, CancellationToken ct)
    {
        var actor = await _actor.GetAccessAsync(ct);
        var user = await _users.QueryTracked().Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == request.Id, ct)
                   ?? throw new NotFoundException(ErrorCodes.User.NotFound, "User not found.");
        UserAccounts.EnsureMayManage(actor, user.Role!.Code);

        user.PasswordHash = _hasher.Hash(request.Request.Password);
        user.MustChangePassword = true;
        user.SessionVersion++;
        // A "forgot password" link mailed earlier would undo the temporary password: it stops working.
        var now = DateTime.UtcNow;
        foreach (var link in await _tokens.QueryTracked().OpenForUserAsync(user.TenantID, user.Id, ct)) link.Revoke(now);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("User {ActorId} gave user {UserId} a temporary password", actor.UserId, user.Id);
        return await _users.Query().SummaryAsync(user.Id, actor.RoleCode, ct);
    }
}
