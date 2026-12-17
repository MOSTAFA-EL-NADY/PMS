using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.Login;

public class LoginCommandHandler : IRequestHandler<LoginCommand, AuthResultDto>
{
    private readonly IGenericRepository<User> _users;
    private readonly IPasswordHasher _hasher;
    private readonly IJwtTokenGenerator _jwt;

    public LoginCommandHandler(IGenericRepository<User> users, IPasswordHasher hasher, IJwtTokenGenerator jwt)
    {
        _users = users; _hasher = hasher; _jwt = jwt;
    }

    public async Task<AuthResultDto> Handle(LoginCommand request, CancellationToken ct)
    {
        var email = request.Request.Email.Trim().ToLower();

        // No tenant context at login → bypass the global tenant filter and resolve by email.
        var query = _users.Query().IgnoreQueryFilters()
            .Include(u => u.Role)
            .Include(u => u.Tenant)
            .Where(u => u.Email == email && u.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Request.TenantSlug))
        {
            var slug = request.Request.TenantSlug.Trim().ToLower();
            query = query.Where(u => u.Tenant!.Slug == slug);
        }

        var user = await query.FirstOrDefaultAsync(ct);
        if (user is null || !_hasher.Verify(request.Request.Password, user.PasswordHash))
            throw new BusinessRuleException(ErrorCodes.Auth.InvalidCredentials, "Invalid email or password.");

        // Tenant is a required FK and is included above, so its name and currency are always there.
        var roleName = user.Role?.Name ?? "Cashier";
        var token = _jwt.Generate(user, roleName);

        return new AuthResultDto
        {
            Token = token.Token,
            ExpiresAt = token.ExpiresAt,
            User = new UserDto
            {
                Id = user.Id, Username = user.Username, Email = user.Email, Role = roleName,
                TenantId = user.TenantID, TenantName = user.Tenant!.Name, StoreId = user.StoreId,
                PreferredLanguage = user.PreferredLanguage,
                CurrencyCode = user.Tenant!.CurrencyCode
            }
        };
    }
}
