using MediatR;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common.Accounts;
using PMS.Admin.Application.Common.Audit;
using PMS.Admin.Application.Common.Interfaces;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Auth.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Platform;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Auth.ConfirmTotpSetup;

public sealed class ConfirmAdminTotpSetupCommandHandler : IRequestHandler<ConfirmAdminTotpSetupCommand, AdminSessionDto>
{
    private readonly IGenericRepository<PlatformAdmin> _admins;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly ICurrentAdmin _current;
    private readonly ITotpService _totp;
    private readonly IAdminSecretProtector _protector;
    private readonly IAdminTokenIssuer _tokens;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _clock;
    private readonly ILogger<ConfirmAdminTotpSetupCommandHandler> _logger;

    public ConfirmAdminTotpSetupCommandHandler(IGenericRepository<PlatformAdmin> admins, IGenericRepository<PlatformAuditEntry> audit,
        ICurrentAdmin current, ITotpService totp, IAdminSecretProtector protector, IAdminTokenIssuer tokens, IUnitOfWork uow,
        TimeProvider clock, ILogger<ConfirmAdminTotpSetupCommandHandler> logger)
    {
        _admins = admins; _audit = audit; _current = current; _totp = totp; _protector = protector; _tokens = tokens;
        _uow = uow; _clock = clock; _logger = logger;
    }

    public async Task<AdminSessionDto> Handle(ConfirmAdminTotpSetupCommand request, CancellationToken ct)
    {
        var admin = await _admins.CurrentTrackedAsync(_current, ct);
        var now = _clock.GetUtcNow().UtcDateTime;
        admin.EnsureNotLocked(now);
        if (admin.TotpEnabled)
            throw new UnauthorizedException(ErrorCodes.Auth.InvalidToken, "Two-factor sign-in is already set up.");
        if (admin.PendingTotpSecret is null)
            throw new BusinessRuleException(ErrorCodes.Platform.TotpSetupNotStarted, "Start the two-factor setup first.");

        var step = _totp.Verify(_protector.Unprotect(admin.PendingTotpSecret), request.Code, lastUsedStep: null);
        if (step is null)
        {
            admin.RecordFailure(now);
            await _uow.SaveChangesAsync(ct);
            _logger.LogWarning("Admin two-factor setup failed: wrong code for admin {AdminId}", admin.Id);
            throw new BusinessRuleException(ErrorCodes.Platform.TotpInvalid, "The code is wrong or has expired.");
        }

        admin.TotpSecret = admin.PendingTotpSecret;
        admin.PendingTotpSecret = null;
        admin.LastTotpStep = step;
        admin.RecordSuccess(now);
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.TotpEnabled, _current, targetId: admin.Id), ct);
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.SignedIn, _current, targetId: admin.Id), ct);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Admin {AdminId} set up two-factor sign-in and signed in", admin.Id);
        return _tokens.Session(admin);
    }
}
