using MediatR;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.DesktopSystem.Common;

namespace PMS.Application.Features.DesktopSystem.RestoreBackup;

public class RestoreBackupCommandHandler : IRequestHandler<RestoreBackupCommand>
{
    private readonly IEditionInfo _edition;
    private readonly IBackupService _backups;
    private readonly ILogger<RestoreBackupCommandHandler> _logger;

    public RestoreBackupCommandHandler(IEditionInfo edition, IBackupService backups, ILogger<RestoreBackupCommandHandler> logger)
    {
        _edition = edition; _backups = backups; _logger = logger;
    }

    public async Task Handle(RestoreBackupCommand command, CancellationToken ct)
    {
        DesktopOnly.Ensure(_edition);
        await _backups.RestoreLocalAsync(command.Name, ct);
        _logger.LogWarning("Data restored from a local backup");
    }
}
