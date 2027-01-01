using PMS.Application.Common.Identity;
using MediatR;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.Application.Features.Identity.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.DesktopSystem.RecoverPassword;

/// <summary>
/// A wrong key and an email that isn't the owner's get the same <c>DESKTOP.INVALID_RECOVERY_KEY</c>,
/// so the answer says nothing about which accounts exist. The sign-in rate limit applies.
/// </summary>
public class RecoverPasswordCommandHandler : IRequestHandler<RecoverPasswordCommand>
{
    private readonly IEditionInfo _edition;
    private readonly IRecoveryKeyStore _keys;
    private readonly IGenericRepository<User> _users;
    private readonly IPasswordHasher _hasher;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<RecoverPasswordCommandHandler> _logger;

    public RecoverPasswordCommandHandler(IEditionInfo edition, IRecoveryKeyStore keys, IGenericRepository<User> users,
        IPasswordHasher hasher, IUnitOfWork uow, ILogger<RecoverPasswordCommandHandler> logger)
    {
        _edition = edition; _keys = keys; _users = users; _hasher = hasher; _uow = uow; _logger = logger;
    }

    public async Task Handle(RecoverPasswordCommand command, CancellationToken ct)
    {
        DesktopOnly.Ensure(_edition);
        var r = command.Request;
        var keyMatches = _keys.Matches(r.RecoveryKey);
        var user = await _users.QueryTracked().FindActiveAdminByEmailAsync(UserEmails.Normalize(r.Email), RoleCodes.Admin, ct);
        if (!keyMatches || user is null)
        {
            _logger.LogWarning("Password recovery refused: wrong recovery key or not the owner's email");
            throw new BusinessRuleException(ErrorCodes.Desktop.InvalidRecoveryKey, "The recovery key or the email is wrong.");
        }

        user.PasswordHash = _hasher.Hash(r.NewPassword);
        user.MustChangePassword = false;
        user.SessionVersion++;
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Password set with the recovery key for user {UserId}", user.Id);
    }
}
