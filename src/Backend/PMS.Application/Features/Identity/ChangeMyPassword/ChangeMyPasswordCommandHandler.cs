using PMS.Application.Common.Subscriptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Identity.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.ChangeMyPassword;

public class ChangeMyPasswordCommandHandler : IRequestHandler<ChangeMyPasswordCommand, AuthResultDto>
{
    private readonly ILogger<ChangeMyPasswordCommandHandler> _logger;
    private readonly IGenericRepository<User> _users;
    private readonly IPasswordHasher _hasher;
    private readonly IJwtTokenGenerator _jwt;
    private readonly IGenericRepository<PasswordResetToken> _tokens;
    private readonly IUnitOfWork _uow;

    public ChangeMyPasswordCommandHandler(IGenericRepository<User> users, IPasswordHasher hasher, IJwtTokenGenerator jwt, IGenericRepository<PasswordResetToken> tokens,
        IUnitOfWork uow, ILogger<ChangeMyPasswordCommandHandler> logger, ICurrentSubscriptionStatus subscription)
    {
        _users = users; _hasher = hasher; _jwt = jwt; _tokens = tokens; _uow = uow; _logger = logger; _subscription = subscription;
    }

    private readonly ICurrentSubscriptionStatus _subscription;

    public async Task<AuthResultDto> Handle(ChangeMyPasswordCommand request, CancellationToken ct)
    {
        var user = await _users.QueryTracked()
                       .Include(u => u.Role).ThenInclude(r => r!.Permissions)
                       .Include(u => u.Tenant)
                       .FirstOrDefaultAsync(u => u.Id == request.UserId, ct)
                   ?? throw new NotFoundException(ErrorCodes.Auth.UserNotFound, "User not found.");

        if (!_hasher.Verify(request.Request.CurrentPassword, user.PasswordHash))
            throw new BusinessRuleException(ErrorCodes.Auth.WrongPassword, "The current password is wrong.");

        user.PasswordHash = _hasher.Hash(request.Request.NewPassword);
        user.MustChangePassword = false;
        user.SessionVersion++;
        // Links mailed before the change no longer reset the password.
        var now = DateTime.UtcNow;
        foreach (var link in await _tokens.QueryTracked().OpenForUserAsync(user.TenantID, user.Id, ct)) link.Revoke(now);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("User {UserId} changed their password", user.Id);

        var token = _jwt.Generate(user, user.Role!.Code);
        return new AuthResultDto
        {
            Token = token.Token,
            ExpiresAt = token.ExpiresAt,
            User = new UserDto
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                Role = user.Role.Code,
                Permissions = user.Role.Permissions.Select(p => p.PermissionKey).Order(StringComparer.Ordinal).ToList(),
                MustChangePassword = false,
                TenantId = user.TenantID,
                TenantName = user.Tenant!.Name,
                StoreId = user.StoreId,
                PreferredLanguage = user.PreferredLanguage,
                CurrencyCode = user.Tenant.CurrencyCode,
                TimeZone = user.Tenant.TimeZone,
                Subscription = await _subscription.GetAsync(ct),
            },
        };
    }
}
