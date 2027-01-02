using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Common.Audit;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Users.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Identity;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Platform;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Users.SendTenantUserPasswordLink;

public sealed class SendTenantUserPasswordLinkCommandHandler : IRequestHandler<SendTenantUserPasswordLinkCommand, Unit>
{
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<PasswordResetToken> _tokens;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly IAccountEmails _emails;
    private readonly ICurrentAdmin _admin;
    private readonly TimeProvider _clock;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<SendTenantUserPasswordLinkCommandHandler> _logger;

    public SendTenantUserPasswordLinkCommandHandler(IGenericRepository<User> users, IGenericRepository<PasswordResetToken> tokens,
        IGenericRepository<PlatformAuditEntry> audit, IAccountEmails emails, ICurrentAdmin admin, TimeProvider clock,
        IUnitOfWork uow, ILogger<SendTenantUserPasswordLinkCommandHandler> logger)
    {
        _users = users; _tokens = tokens; _audit = audit; _emails = emails; _admin = admin; _clock = clock; _uow = uow; _logger = logger;
    }

    public async Task<Unit> Handle(SendTenantUserPasswordLinkCommand request, CancellationToken ct)
    {
        var user = await _users.Query().AcrossTenants().Include(u => u.Tenant)
                       .FirstOrDefaultAsync(u => u.TenantID == request.TenantId && u.Id == request.UserId, ct)
                   ?? throw new NotFoundException(ErrorCodes.User.NotFound, "User not found.");
        // The link wouldn't work: resetting refuses a disabled user or a suspended shop.
        if (!user.Tenant!.IsActive)
            throw new BusinessRuleException(ErrorCodes.Platform.TenantSuspended, "The tenant is suspended.");
        if (!user.IsActive)
            throw new BusinessRuleException(ErrorCodes.Platform.UserInactive, "The user is disabled.");

        // The shop's "forgot password" (this user's own links) rules apply: the limit, and only the newest link works.
        var now = _clock.GetUtcNow().UtcDateTime;
        var links = _tokens.QueryTracked().AcrossTenants().Where(t => t.TenantID == user.TenantID && t.UserId == user.Id);
        if (await links.CountAsync(t => t.CreatedAt >= now.AddHours(-1), ct) >= PasswordResetRules.MaxRequestsPerHour)
            throw new BusinessRuleException(ErrorCodes.Platform.ResetLimitReached, "Too many password links this hour.",
                ("max", PasswordResetRules.MaxRequestsPerHour));
        foreach (var open in await links.Where(t => t.UsedAt == null && t.RevokedAt == null).ToListAsync(ct))
            open.Revoke(now);

        var token = PasswordResetRules.NewToken();
        await _tokens.AddAsync(new PasswordResetToken
        {
            // The admin has no tenant: the row is stamped with the user's own.
            TenantID = user.TenantID,
            UserId = user.Id,
            TokenHash = PasswordResetRules.Hash(token),
            ExpiresAt = now.AddMinutes(PasswordResetRules.TokenLifetimeMinutes),
        }, ct);
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.PasswordLinkSent, _admin, user.TenantID, user.Id), ct);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Admin {AdminId} sent a password link to user {UserId} of tenant {TenantId}", _admin.AdminId, user.Id, user.TenantID);

        // Sending never fails the request (the email service logs a failure).
        await _emails.SendPasswordResetAsync(user.Email, user.Username, user.PreferredLanguage, token,
            PasswordResetRules.TokenLifetimeMinutes, ct);
        return Unit.Value;
    }
}
