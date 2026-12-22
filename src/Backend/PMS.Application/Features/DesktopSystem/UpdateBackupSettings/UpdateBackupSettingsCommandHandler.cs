using MediatR;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.DesktopSystem.UpdateBackupSettings;

public class UpdateBackupSettingsCommandHandler : IRequestHandler<UpdateBackupSettingsCommand, BackupSettingsDto>
{
    private readonly IEditionInfo _edition;
    private readonly IBackupService _backups;

    public UpdateBackupSettingsCommandHandler(IEditionInfo edition, IBackupService backups)
    {
        _edition = edition; _backups = backups;
    }

    public Task<BackupSettingsDto> Handle(UpdateBackupSettingsCommand command, CancellationToken ct)
    {
        DesktopOnly.Ensure(_edition);
        return _backups.SaveSettingsAsync(command.Request, ct);
    }
}
