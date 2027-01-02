using PMS.Application.Common.Identity;
using MediatR;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Identity.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Identity.ResetPassword;

/// <summary>
/// One save: the new password, the link used, the user's other open links revoked, and their session
/// version bumped so every token issued before stops working. A temporary password is cleared too.
/// A wrong, expired, used or replaced link — or one whose user or organization is disabled — gets the
/// same <c>AUTH.RESET_TOKEN_INVALID</c>, so the answer tells nothing about the account.
/// </summary>
public class ResetPasswordCommandHandler : IRequestHandler<ResetPasswordCommand>
{
    private readonly ILogger<ResetPasswordCommandHandler> _logger;
    private readonly IGenericRepository<PasswordResetToken> _tokens;
    private readonly IPasswordHasher _hasher;
    private readonly IUnitOfWork _uow;

    public ResetPasswordCommandHandler(IGenericRepository<PasswordResetToken> tokens, IPasswordHasher hasher, IUnitOfWork uow, ILogger<ResetPasswordCommandHandler> logger)
    {
        _tokens = tokens; _hasher = hasher; _uow = uow; _logger = logger;
    }

    public async Task Handle(ResetPasswordCommand command, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var link = await _tokens.QueryTracked().FindByHashAsync(PasswordResetRules.Hash(command.Request.Token.Trim()), ct);
        if (link is not { User: { IsActive: true, Tenant.IsActive: true } user } || !link.IsUsable(now))
            throw new BusinessRuleException(ErrorCodes.Auth.ResetTokenInvalid, "This reset link is wrong, expired or already used.");

        link.Use(now);
        foreach (var other in await _tokens.QueryTracked().OpenForUserAsync(user.TenantID, user.Id, ct))
            if (other.Id != link.Id) other.Revoke(now);

        user.PasswordHash = _hasher.Hash(command.Request.NewPassword);
        user.MustChangePassword = false;
        user.SessionVersion++;
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Password reset by link for user {UserId} of tenant {TenantId}", user.Id, user.TenantID);
    }
}
