using MediatR;
using Microsoft.Extensions.Logging;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.DesktopSystem.ActivateLicense;

public class ActivateLicenseCommandHandler : IRequestHandler<ActivateLicenseCommand, LicenseStatusDto>
{
    private readonly IEditionInfo _edition;
    private readonly ILicenseService _license;
    private readonly ILogger<ActivateLicenseCommandHandler> _logger;

    public ActivateLicenseCommandHandler(IEditionInfo edition, ILicenseService license, ILogger<ActivateLicenseCommandHandler> logger)
    {
        _edition = edition; _license = license; _logger = logger;
    }

    public async Task<LicenseStatusDto> Handle(ActivateLicenseCommand command, CancellationToken ct)
    {
        DesktopOnly.Ensure(_edition);
        var status = await _license.ActivateAsync(command.Request.License, ct);
        _logger.LogInformation("License {LicenseId} activated on this PC", status.LicenseId);
        return status;
    }
}
