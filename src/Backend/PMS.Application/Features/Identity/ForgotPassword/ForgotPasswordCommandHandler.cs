using PMS.Application.Common.Identity;
using MediatR;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.SharedKernel.Common;
using PMS.Application.Features.Identity.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;

namespace PMS.Application.Features.Identity.ForgotPassword;

/// <summary>
/// For an active user of an active organization: revokes their open links, stores the hash of a new
/// one valid <see cref="PasswordResetRules.TokenLifetimeMinutes"/> minutes, and emails it in their
/// language. Nothing happens for an unknown or disabled account, or past
/// <see cref="PasswordResetRules.MaxRequestsPerHour"/> links in an hour — and the caller can't tell.
/// </summary>
public class ForgotPasswordCommandHandler : IRequestHandler<ForgotPasswordCommand>
{
    private readonly ILogger<ForgotPasswordCommandHandler> _logger;
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<PasswordResetToken> _tokens;
    private readonly IAccountEmails _emails;
    private readonly IUnitOfWork _uow;
    private readonly IEditionInfo _edition;

    public ForgotPasswordCommandHandler(IGenericRepository<User> users, IGenericRepository<PasswordResetToken> tokens,
        IAccountEmails emails, IUnitOfWork uow, IEditionInfo edition, ILogger<ForgotPasswordCommandHandler> logger)
    {
        _users = users; _tokens = tokens; _emails = emails; _uow = uow; _edition = edition; _logger = logger;
    }

    public async Task Handle(ForgotPasswordCommand command, CancellationToken ct)
    {
        // Desktop edition: no email leaves the PC. The owner uses the recovery key, staff ask the owner.
        if (_edition.IsDesktop)
            throw new BusinessRuleException(ErrorCodes.Desktop.EmailResetUnavailable, "There is no email on the desktop edition.");

        var user = await _users.Query().FindActiveByEmailAsync(UserEmails.Normalize(command.Request.Email), ct);
        if (user is null)
        {
            _logger.LogInformation("Password reset asked for an email with no active account");
            return;
        }

        var now = DateTime.UtcNow;
        if (await _tokens.Query().CountSinceAsync(user.TenantID, user.Id, now.AddHours(-1), ct) >= PasswordResetRules.MaxRequestsPerHour)
        {
            _logger.LogWarning("Password reset for user {UserId} skipped: {Max} links sent in the last hour", user.Id, PasswordResetRules.MaxRequestsPerHour);
            return;
        }

        // Only the newest link works.
        foreach (var open in await _tokens.QueryTracked().OpenForUserAsync(user.TenantID, user.Id, ct))
            open.Revoke(now);

        var token = PasswordResetRules.NewToken();
        await _tokens.AddAsync(new PasswordResetToken
        {
            // No tenant context before sign-in: the row is stamped with the user's own tenant.
            TenantID = user.TenantID,
            UserId = user.Id,
            TokenHash = PasswordResetRules.Hash(token),
            ExpiresAt = now.AddMinutes(PasswordResetRules.TokenLifetimeMinutes),
        }, ct);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Password reset link issued for user {UserId} of tenant {TenantId}", user.Id, user.TenantID);

        // Sending never fails the request (the email service logs a failure), so the answer stays the same.
        await _emails.SendPasswordResetAsync(user.Email, user.Username, user.PreferredLanguage, token,
            PasswordResetRules.TokenLifetimeMinutes, ct);
    }
}
