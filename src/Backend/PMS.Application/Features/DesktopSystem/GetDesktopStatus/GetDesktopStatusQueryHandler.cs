using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.DesktopSystem.GetDesktopStatus;

public class GetDesktopStatusQueryHandler : IRequestHandler<GetDesktopStatusQuery, DesktopStatusDto>
{
    private readonly IEditionInfo _edition;
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly ILicenseService _license;

    public GetDesktopStatusQueryHandler(IEditionInfo edition, IGenericRepository<Tenant> tenants, ILicenseService license)
    {
        _edition = edition; _tenants = tenants; _license = license;
    }

    public async Task<DesktopStatusDto> Handle(GetDesktopStatusQuery request, CancellationToken ct)
    {
        var dto = new DesktopStatusDto { Edition = _edition.Edition, AppVersion = _edition.AppVersion };
        if (!_edition.IsDesktop) return dto;

        dto.SetupRequired = !await _tenants.Query().AnyAsync(ct);
        var license = await _license.GetStatusAsync(ct);
        dto.LicenseState = license.State;
        dto.TrialEndsAt = license.TrialEndsAt;
        return dto;
    }
}
