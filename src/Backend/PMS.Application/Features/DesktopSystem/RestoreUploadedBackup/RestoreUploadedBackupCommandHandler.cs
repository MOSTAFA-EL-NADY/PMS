using MediatR;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.DesktopSystem.Common;

namespace PMS.Application.Features.DesktopSystem.RestoreUploadedBackup;

public class RestoreUploadedBackupCommandHandler : IRequestHandler<RestoreUploadedBackupCommand>
{
    private readonly IEditionInfo _edition;
    private readonly IBackupService _backups;
    private readonly ILogger<RestoreUploadedBackupCommandHandler> _logger;

    public RestoreUploadedBackupCommandHandler(IEditionInfo edition, IBackupService backups, ILogger<RestoreUploadedBackupCommandHandler> logger)
    {
        _edition = edition; _backups = backups; _logger = logger;
    }

    public async Task Handle(RestoreUploadedBackupCommand command, CancellationToken ct)
    {
        DesktopOnly.Ensure(_edition);
        await _backups.RestoreUploadAsync(command.Backup, command.RecoveryKey, ct);
        _logger.LogWarning("Data restored from an uploaded backup");
    }
}
