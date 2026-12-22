using MediatR;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.DesktopSystem.ExportLogs;

public class ExportLogsQueryHandler : IRequestHandler<ExportLogsQuery, FileDownloadDto>
{
    private readonly IEditionInfo _edition;
    private readonly ILogExporter _exporter;

    public ExportLogsQueryHandler(IEditionInfo edition, ILogExporter exporter)
    {
        _edition = edition; _exporter = exporter;
    }

    public Task<FileDownloadDto> Handle(ExportLogsQuery query, CancellationToken ct)
    {
        DesktopOnly.Ensure(_edition);
        return _exporter.ExportAsync(ct);
    }
}
