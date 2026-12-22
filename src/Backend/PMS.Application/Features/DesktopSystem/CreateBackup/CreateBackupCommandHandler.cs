using MediatR;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.DesktopSystem.CreateBackup;

public class CreateBackupCommandHandler : IRequestHandler<CreateBackupCommand, BackupDto>
{
    private readonly IEditionInfo _edition;
    private readonly IBackupService _backups;

    public CreateBackupCommandHandler(IEditionInfo edition, IBackupService backups)
    {
        _edition = edition; _backups = backups;
    }

    public Task<BackupDto> Handle(CreateBackupCommand command, CancellationToken ct)
    {
        DesktopOnly.Ensure(_edition);
        return _backups.CreateAsync(BackupKinds.Manual, ct);
    }
}
