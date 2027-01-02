using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.Login;

public class LoginCommandHandler : IRequestHandler<LoginCommand, AuthResultDto>
{
    private readonly ILogger<LoginCommandHandler> _logger;
    private readonly IGenericRepository<User> _users;
    private readonly IPasswordHasher _hasher;
    private readonly IJwtTokenGenerator _jwt;
    private readonly IGenericRepository<RolePermission> _rolePermissions;
    private readonly IUnitOfWork _uow;

    public LoginCommandHandler(IGenericRepository<User> users, IPasswordHasher hasher, IJwtTokenGenerator jwt,
        IGenericRepository<RolePermission> rolePermissions, IUnitOfWork uow, ILogger<LoginCommandHandler> logger)
    {
        _users = users; _hasher = hasher; _jwt = jwt; _rolePermissions = rolePermissions; _uow = uow; _logger = logger;
    }

    public async Task<AuthResultDto> Handle(LoginCommand request, CancellationToken ct)
    {
        var email = request.Request.Email.Trim().ToLower();

        // No tenant context at login → bypass the global tenant filter and resolve by email.
        var query = _users.QueryTracked().IgnoreQueryFilters()
            .Include(u => u.Role)
            .Include(u => u.Tenant)
            .Where(u => u.Email == email);

        if (!string.IsNullOrWhiteSpace(request.Request.TenantSlug))
        {
            var slug = request.Request.TenantSlug.Trim().ToLower();
            query = query.Where(u => u.Tenant!.Slug == slug);
        }

        var user = await query.FirstOrDefaultAsync(ct);
        // The typed email is never logged (personal data): an unknown one is logged as such, a known one by id.
        if (user is null)
        {
            _logger.LogWarning("Sign-in failed: no account with that email");
            throw new BusinessRuleException(ErrorCodes.Auth.InvalidCredentials, "Invalid email or password.");
        }
        if (!_hasher.Verify(request.Request.Password, user.PasswordHash))
        {
            _logger.LogWarning("Sign-in failed: wrong password for user {UserId} of tenant {TenantId}", user.Id, user.TenantID);
            throw new BusinessRuleException(ErrorCodes.Auth.InvalidCredentials, "Invalid email or password.");
        }
        // Only after the password is right, so the message tells a stranger nothing about the account.
        if (!user.Tenant!.IsActive)
        {
            _logger.LogWarning("Sign-in refused: tenant {TenantId} of user {UserId} is suspended", user.TenantID, user.Id);
            throw new ForbiddenException(ErrorCodes.Auth.TenantSuspended, "This business has been suspended.");
        }
        if (!user.IsActive)
        {
            _logger.LogWarning("Sign-in refused: user {UserId} of tenant {TenantId} is disabled", user.Id, user.TenantID);
            throw new UnauthorizedException(ErrorCodes.Auth.UserDisabled, "This user has been disabled.");
        }

        user.LastLoginAt = DateTime.UtcNow;
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("User {UserId} of tenant {TenantId} signed in", user.Id, user.TenantID);

        // Tenant and Role are required FKs and are included above.
        var roleCode = user.Role!.Code;
        var token = _jwt.Generate(user, roleCode);
        // Login has no tenant context yet, so read the role's keys past the tenant filter, by role id.
        var permissions = await _rolePermissions.Query().IgnoreQueryFilters()
            .Where(p => p.TenantID == user.TenantID && p.RoleId == user.RoleId)
            .Select(p => p.PermissionKey)
            .OrderBy(k => k)
            .ToListAsync(ct);

        return new AuthResultDto
        {
            Token = token.Token,
            ExpiresAt = token.ExpiresAt,
            User = new UserDto
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                Role = roleCode,
                Permissions = permissions,
                MustChangePassword = user.MustChangePassword,
                TenantId = user.TenantID,
                TenantName = user.Tenant!.Name,
                StoreId = user.StoreId,
                PreferredLanguage = user.PreferredLanguage,
                CurrencyCode = user.Tenant!.CurrencyCode,
                TimeZone = user.Tenant.TimeZone
            }
        };
    }
}
