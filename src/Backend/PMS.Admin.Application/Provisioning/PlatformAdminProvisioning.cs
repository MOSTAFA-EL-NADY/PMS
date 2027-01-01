using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common.Audit;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Identity;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Platform;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Provisioning;

/// <summary>
/// What the command line does (<c>PMS.Admin.Api -- platform-admin …</c>), never an HTTP request: make
/// the first admin, and get back in after a lost phone or password. Whoever runs it is at the
/// server with its secrets, so it needs no sign-in. Every change goes in the audit log.
/// </summary>
public interface IPlatformAdminProvisioning
{
    /// <summary>A new admin, who sets up two-factor sign-in at the first sign-in. Returns the new id.</summary>
    Task<Guid> CreateAsync(string email, string name, string password, CancellationToken ct);

    /// <summary>Clears two-factor setup (lost phone): the next sign-in sets it up again. Ends every session.</summary>
    Task ResetTotpAsync(string email, CancellationToken ct);

    /// <summary>A new password (forgotten one). Ends every session.</summary>
    Task ResetPasswordAsync(string email, string password, CancellationToken ct);
}

public sealed class PlatformAdminProvisioning : IPlatformAdminProvisioning
{
    private readonly IGenericRepository<PlatformAdmin> _admins;
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly IPasswordHasher _hasher;
    private readonly IUnitOfWork _uow;

    public PlatformAdminProvisioning(IGenericRepository<PlatformAdmin> admins, IGenericRepository<User> users,
        IGenericRepository<PlatformAuditEntry> audit, IPasswordHasher hasher, IUnitOfWork uow)
    {
        _admins = admins; _users = users; _audit = audit; _hasher = hasher; _uow = uow;
    }

    public async Task<Guid> CreateAsync(string email, string name, string password, CancellationToken ct)
    {
        var normalized = UserEmails.Normalize(email);
        if (normalized.Length is 0 or > FieldLengths.Email || !normalized.Contains('@'))
            throw new BusinessRuleException(ErrorCodes.Validation.Email, "Enter a valid email address.");
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > FieldLengths.AdminName)
            throw new BusinessRuleException(ErrorCodes.Validation.Required, $"Enter a name of at most {FieldLengths.AdminName} characters.");
        EnsurePassword(password);
        // One email, one account anywhere in PMS: not a shop user's either.
        if (await _users.Query().IsTakenAnywhereAsync(_admins.Query(), normalized, ct))
            throw new BusinessRuleException(ErrorCodes.Auth.EmailTaken, "An account with this email already exists.");

        var admin = new PlatformAdmin { Email = normalized, Name = name.Trim(), PasswordHash = _hasher.Hash(password) };
        await _admins.AddAsync(admin, ct);
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.AdminCreated, adminId: null, ipAddress: null, targetId: admin.Id), ct);
        await _uow.SaveNewAccountAsync(_users.Query(), _admins.Query(), normalized, ErrorCodes.Auth.EmailTaken, ct);
        return admin.Id;
    }

    public async Task ResetTotpAsync(string email, CancellationToken ct)
    {
        var admin = await FindAsync(email, ct);
        admin.TotpSecret = null;
        admin.PendingTotpSecret = null;
        admin.LastTotpStep = null;
        admin.SessionVersion++;
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.TotpReset, adminId: null, ipAddress: null, targetId: admin.Id), ct);
        await _uow.SaveChangesAsync(ct);
    }

    public async Task ResetPasswordAsync(string email, string password, CancellationToken ct)
    {
        EnsurePassword(password);
        var admin = await FindAsync(email, ct);
        admin.PasswordHash = _hasher.Hash(password);
        admin.SessionVersion++;
        admin.FailedSignIns = 0;
        admin.LockedUntil = null;
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.PasswordChanged, adminId: null, ipAddress: null, targetId: admin.Id), ct);
        await _uow.SaveChangesAsync(ct);
    }

    private static void EnsurePassword(string password)
    {
        if (password.Length < PasswordRules.MinLength || password.Length > PasswordRules.MaxLength)
            throw new BusinessRuleException(ErrorCodes.Validation.LengthRange,
                $"The password must be {PasswordRules.MinLength} to {PasswordRules.MaxLength} characters.");
    }

    private async Task<PlatformAdmin> FindAsync(string email, CancellationToken ct)
    {
        var normalized = UserEmails.Normalize(email);
        return await _admins.QueryTracked().FirstOrDefaultAsync(a => a.Email == normalized, ct)
               ?? throw new NotFoundException(ErrorCodes.Auth.UserNotFound, "No platform admin has this email.");
    }
}
