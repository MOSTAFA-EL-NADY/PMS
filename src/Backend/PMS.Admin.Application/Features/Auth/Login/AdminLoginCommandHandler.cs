using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common.Accounts;
using PMS.Admin.Application.Common.Interfaces;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Auth.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Identity;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Auth.Login;

public sealed class AdminLoginCommandHandler : IRequestHandler<AdminLoginCommand, AdminSignInStepDto>
{
    private readonly IGenericRepository<PlatformAdmin> _admins;
    private readonly IPasswordHasher _hasher;
    private readonly IAdminTokenIssuer _tokens;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _clock;
    private readonly ILogger<AdminLoginCommandHandler> _logger;

    public AdminLoginCommandHandler(IGenericRepository<PlatformAdmin> admins, IPasswordHasher hasher, IAdminTokenIssuer tokens,
        IUnitOfWork uow, TimeProvider clock, ILogger<AdminLoginCommandHandler> logger)
    {
        _admins = admins; _hasher = hasher; _tokens = tokens; _uow = uow; _clock = clock; _logger = logger;
    }

    public async Task<AdminSignInStepDto> Handle(AdminLoginCommand request, CancellationToken ct)
    {
        var email = UserEmails.Normalize(request.Email);
        var admin = await _admins.QueryTracked().FirstOrDefaultAsync(a => a.Email == email, ct);
        // The typed email is never logged (personal data).
        if (admin is null)
        {
            _logger.LogWarning("Admin sign-in failed: no admin with that email");
            throw new BusinessRuleException(ErrorCodes.Auth.InvalidCredentials, "Invalid email or password.");
        }

        var now = _clock.GetUtcNow().UtcDateTime;
        if (!_hasher.Verify(request.Password, admin.PasswordHash))
        {
            // While paused, a wrong password doesn't extend the pause; it is still only "wrong".
            if (!admin.IsLocked(now))
            {
                admin.RecordFailure(now);
                await _uow.SaveChangesAsync(ct);
            }
            _logger.LogWarning("Admin sign-in failed: wrong password for admin {AdminId}", admin.Id);
            throw new BusinessRuleException(ErrorCodes.Auth.InvalidCredentials, "Invalid email or password.");
        }
        // Only after the password is right, so a stranger learns nothing about the account.
        admin.EnsureNotLocked(now);
        if (!admin.IsActive)
        {
            _logger.LogWarning("Admin sign-in refused: admin {AdminId} is disabled", admin.Id);
            throw new UnauthorizedException(ErrorCodes.Auth.UserDisabled, "This platform admin has been disabled.");
        }

        var next = admin.TotpEnabled ? AdminTokenPurposes.TotpVerify : AdminTokenPurposes.TotpSetup;
        var step = _tokens.IssueStep(admin, next);
        return new AdminSignInStepDto(step.Token, step.ExpiresAt, next);
    }
}
