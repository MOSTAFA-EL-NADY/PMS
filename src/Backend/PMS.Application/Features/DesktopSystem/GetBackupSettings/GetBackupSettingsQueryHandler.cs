using MediatR;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.DesktopSystem.GetBackupSettings;

public class GetBackupSettingsQueryHandler : IRequestHandler<GetBackupSettingsQuery, BackupSettingsDto>
{
    private readonly IEditionInfo _edition;
    private readonly IBackupService _backups;

    public GetBackupSettingsQueryHandler(IEditionInfo edition, IBackupService backups)
    {
        _edition = edition; _backups = backups;
    }

    public Task<BackupSettingsDto> Handle(GetBackupSettingsQuery query, CancellationToken ct)
    {
        DesktopOnly.Ensure(_edition);
        return Task.FromResult(_backups.GetSettings());
    }
}
