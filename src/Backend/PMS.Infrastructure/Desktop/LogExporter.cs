using System.IO.Compression;
using PMS.Application.Common.Desktop;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Settings;

namespace PMS.Infrastructure.Desktop;

/// <summary>
/// Settings → Support → Export logs: a zip of the API's JSON log files (<c>pms-*.json</c>), for the
/// owner to send to support by hand. The database's own log isn't included (it can quote SQL).
/// </summary>
public sealed class LogExporter : ILogExporter
{
    private readonly DesktopSettings _settings;

    public LogExporter(DesktopSettings settings) => _settings = settings;

    public async Task<FileDownloadDto> ExportAsync(CancellationToken ct)
    {
        var folder = _settings.Folder(DesktopSettings.LogsFolder);
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            if (Directory.Exists(folder))
                foreach (var file in Directory.EnumerateFiles(folder, "pms-*.json"))
                {
                    var entry = archive.CreateEntry(Path.GetFileName(file), CompressionLevel.Optimal);
                    // The log writer still has today's file open: read it without locking it.
                    await using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    await using var output = entry.Open();
                    await input.CopyToAsync(output, ct);
                }
        }

        return new FileDownloadDto
        {
            FileName = $"pms-logs-{DateTime.UtcNow:yyyyMMdd-HHmmss}.zip",
            ContentType = "application/zip",
            Content = buffer.ToArray(),
        };
    }
}
