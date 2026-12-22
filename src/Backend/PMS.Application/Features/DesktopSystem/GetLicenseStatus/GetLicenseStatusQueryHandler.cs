using MediatR;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.DesktopSystem.GetLicenseStatus;

public class GetLicenseStatusQueryHandler : IRequestHandler<GetLicenseStatusQuery, LicenseStatusDto>
{
    private readonly IEditionInfo _edition;
    private readonly ILicenseService _license;

    public GetLicenseStatusQueryHandler(IEditionInfo edition, ILicenseService license)
    {
        _edition = edition; _license = license;
    }

    public Task<LicenseStatusDto> Handle(GetLicenseStatusQuery request, CancellationToken ct)
    {
        DesktopOnly.Ensure(_edition);
        return _license.GetStatusAsync(ct);
    }
}
