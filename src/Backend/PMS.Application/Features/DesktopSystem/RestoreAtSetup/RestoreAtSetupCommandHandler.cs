using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.DesktopSystem.RestoreAtSetup;

public class RestoreAtSetupCommandHandler : IRequestHandler<RestoreAtSetupCommand>
{
    private readonly IEditionInfo _edition;
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IBackupService _backups;
    private readonly ILogger<RestoreAtSetupCommandHandler> _logger;

    public RestoreAtSetupCommandHandler(IEditionInfo edition, IGenericRepository<Tenant> tenants, IBackupService backups,
        ILogger<RestoreAtSetupCommandHandler> logger)
    {
        _edition = edition; _tenants = tenants; _backups = backups; _logger = logger;
    }

    public async Task Handle(RestoreAtSetupCommand command, CancellationToken ct)
    {
        DesktopOnly.Ensure(_edition);
        if (await _tenants.Query().AnyAsync(ct))
            throw new BusinessRuleException(ErrorCodes.Desktop.SetupAlreadyDone, "This PC already has its shop.");
        await _backups.RestoreUploadAsync(command.Backup, command.RecoveryKey, ct);
        _logger.LogWarning("Shop restored from a backup at first-run setup");
    }
}
