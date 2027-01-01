using MediatR;
using Microsoft.Extensions.Logging;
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

namespace PMS.Admin.Application.Features.Auth.ChangeAdminPassword;

public sealed class ChangeAdminPasswordCommandHandler : IRequestHandler<ChangeAdminPasswordCommand, AdminSessionDto>
{
    private readonly IGenericRepository<PlatformAdmin> _admins;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly ICurrentAdmin _current;
    private readonly IPasswordHasher _hasher;
    private readonly IAdminTokenIssuer _tokens;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<ChangeAdminPasswordCommandHandler> _logger;

    public ChangeAdminPasswordCommandHandler(IGenericRepository<PlatformAdmin> admins, IGenericRepository<PlatformAuditEntry> audit,
        ICurrentAdmin current, IPasswordHasher hasher, IAdminTokenIssuer tokens, IUnitOfWork uow,
        ILogger<ChangeAdminPasswordCommandHandler> logger)
    {
        _admins = admins; _audit = audit; _current = current; _hasher = hasher; _tokens = tokens; _uow = uow; _logger = logger;
    }

    public async Task<AdminSessionDto> Handle(ChangeAdminPasswordCommand request, CancellationToken ct)
    {
        var admin = await _admins.CurrentTrackedAsync(_current, ct);
        if (!_hasher.Verify(request.CurrentPassword, admin.PasswordHash))
        {
            _logger.LogWarning("Admin password change refused: wrong current password for admin {AdminId}", admin.Id);
            throw new BusinessRuleException(ErrorCodes.Auth.WrongPassword, "The current password is wrong.");
        }

        admin.PasswordHash = _hasher.Hash(request.NewPassword);
        // Every other session (another browser, a stolen token) ends on its next request.
        admin.SessionVersion++;
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.PasswordChanged, _current, targetId: admin.Id), ct);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Admin {AdminId} changed their password", admin.Id);
        return _tokens.Session(admin);
    }
}
