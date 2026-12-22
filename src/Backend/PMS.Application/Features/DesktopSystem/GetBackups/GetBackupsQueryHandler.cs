using MediatR;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.DesktopSystem.GetBackups;

public class GetBackupsQueryHandler : IRequestHandler<GetBackupsQuery, PagedResult<BackupDto>>
{
    private readonly IEditionInfo _edition;
    private readonly IBackupService _backups;
    private readonly IPaginator _paginator;

    public GetBackupsQueryHandler(IEditionInfo edition, IBackupService backups, IPaginator paginator)
    {
        _edition = edition; _backups = backups; _paginator = paginator;
    }

    public async Task<PagedResult<BackupDto>> Handle(GetBackupsQuery query, CancellationToken ct)
    {
        DesktopOnly.Ensure(_edition);
        return _paginator.Paginate(await _backups.ListAsync(ct), query);
    }
}
