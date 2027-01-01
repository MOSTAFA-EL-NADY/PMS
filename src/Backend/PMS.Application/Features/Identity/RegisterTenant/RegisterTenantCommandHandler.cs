using PMS.Application.Common.Identity;
using System.Text.RegularExpressions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Features.Identity.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Identity.RegisterTenant;

public class RegisterTenantCommandHandler : IRequestHandler<RegisterTenantCommand, AuthResultDto>
{
    private readonly ILogger<RegisterTenantCommandHandler> _logger;
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<Store> _stores;
    private readonly IGenericRepository<Role> _roles;
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<PlatformAdmin> _admins;
    private readonly IPasswordHasher _hasher;
    private readonly IJwtTokenGenerator _jwt;
    private readonly IUnitOfWork _uow;
    private readonly IEditionInfo _edition;

    public RegisterTenantCommandHandler(
        IGenericRepository<Tenant> tenants, IGenericRepository<Store> stores,
        IGenericRepository<Role> roles, IGenericRepository<User> users,
        IPasswordHasher hasher, IJwtTokenGenerator jwt, IUnitOfWork uow, IEditionInfo edition, ILogger<RegisterTenantCommandHandler> logger,
        IGenericRepository<PlatformAdmin> admins)
    {
        _admins = admins;
        _tenants = tenants; _stores = stores; _roles = roles; _users = users;
        _hasher = hasher; _jwt = jwt; _uow = uow; _edition = edition; _logger = logger;
    }

    public async Task<AuthResultDto> Handle(RegisterTenantCommand request, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await RegisterAsync(request, ct);
            }
            // Two businesses of the same name registering at the same moment get the same slug, and its
            // unique index refuses the second (regression NEW-07). Nothing was saved and the changes are
            // discarded (SaveNewAccountAsync, which also answers a taken email): the next try sees the
            // other business and takes the next slug.
            catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException && attempt < AccountRules.RegistrationAttempts)
            {
            }
        }
    }

    private async Task<AuthResultDto> RegisterAsync(RegisterTenantCommand request, CancellationToken ct)
    {
        var r = request.Request;

        // Desktop edition: one shop per PC. Registration is the first-run setup and runs once.
        if (_edition.IsDesktop && await _tenants.Query().AnyAsync(ct))
            throw new BusinessRuleException(ErrorCodes.Desktop.SetupAlreadyDone, "This PC already has its shop.");

        // Globally-unique email guard (ignore tenant filter — no tenant context yet).
        if (await _users.Query().IsTakenAnywhereAsync(_admins.Query(), UserEmails.Normalize(r.Email), ct))
            throw new BusinessRuleException(ErrorCodes.Auth.EmailTaken, "An account with this email already exists.");

        var slug = await GenerateUniqueSlugAsync(r.OrganizationName, ct);

        var tenant = new Tenant
        {
            Name = r.OrganizationName.Trim(),
            Slug = slug,
            CurrencyCode = r.CurrencyCode.ToUpper(),
            ContactEmail = UserEmails.Normalize(r.Email),
            ContactPhone = r.ContactPhone,
            // The register screen sends the browser's zone. One the server doesn't know (an old
            // browser) never blocks the sign-up: it falls back to the default, editable in Settings.
            TimeZone = TimeZones.IsKnown(r.TimeZone) ? r.TimeZone!.Trim() : TimeZones.Default,
            IsActive = true
        };
        await _tenants.AddAsync(tenant, ct);

        // Seed the system roles with their default permissions; admin is assigned to the first user.
        var roles = DefaultRolePermissions.CreateSystemRoles(tenant.Id);
        foreach (var role in roles)
            await _roles.AddAsync(role, ct);
        var adminRole = roles.Single(x => x.Code == RoleCodes.Admin);

        var store = new Store
        {
            TenantID = tenant.Id,
            Name = string.IsNullOrWhiteSpace(r.StoreName) ? AccountRules.DefaultStoreName : r.StoreName!.Trim(),
            TimeZone = tenant.TimeZone,
            IsActive = true
        };
        await _stores.AddAsync(store, ct);

        var user = new User
        {
            TenantID = tenant.Id,
            StoreId = store.Id,
            RoleId = adminRole.Id,
            Username = string.IsNullOrWhiteSpace(r.FullName) ? r.Email.Trim() : r.FullName!.Trim(),
            Email = UserEmails.Normalize(r.Email),
            PasswordHash = _hasher.Hash(r.Password),
            PreferredLanguage = string.IsNullOrWhiteSpace(r.PreferredLanguage)
                ? SupportedLanguages.Default
                : r.PreferredLanguage.Trim().ToLowerInvariant(),
            IsActive = true
        };
        await _users.AddAsync(user, ct);

        // Single SaveChanges = one atomic transaction (Tenant + Roles + Store + User).
        await _uow.SaveNewAccountAsync(_users.Query(), _admins.Query(), user.Email, ErrorCodes.Auth.EmailTaken, ct);
        _logger.LogInformation("Tenant {TenantId} registered with admin user {UserId}", user.TenantID, user.Id);

        var token = _jwt.Generate(user, adminRole.Code);
        return new AuthResultDto
        {
            Token = token.Token,
            ExpiresAt = token.ExpiresAt,
            User = new UserDto
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                Role = adminRole.Code,
                Permissions = adminRole.Permissions.Select(p => p.PermissionKey).Order(StringComparer.Ordinal).ToList(),
                TenantId = tenant.Id,
                TenantName = tenant.Name,
                StoreId = store.Id,
                PreferredLanguage = user.PreferredLanguage,
                CurrencyCode = tenant.CurrencyCode,
                TimeZone = tenant.TimeZone
            }
        };
    }

    private async Task<string> GenerateUniqueSlugAsync(string name, CancellationToken ct)
    {
        // Keep letters in any script: an Arabic organization name gets an Arabic slug, not "tenant".
        var baseSlug = Regex.Replace(name.Trim().ToLowerInvariant(), @"[^\p{L}\p{M}\p{N}]+", "-").Trim('-');
        if (string.IsNullOrEmpty(baseSlug)) baseSlug = "tenant";
        var slug = baseSlug;
        var i = 1;
        while (await _tenants.Query().AnyAsync(t => t.Slug == slug, ct))
            slug = $"{baseSlug}-{++i}";
        return slug;
    }
}
