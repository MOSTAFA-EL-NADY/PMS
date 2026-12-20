using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.GetGeneralSettings;

public class GetGeneralSettingsQueryHandler : IRequestHandler<GetGeneralSettingsQuery, GeneralSettingsDto>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly ITenantContext _tenant;

    public GetGeneralSettingsQueryHandler(IGenericRepository<Tenant> tenants, ITenantContext tenant)
    {
        _tenants = tenants; _tenant = tenant;
    }

    public async Task<GeneralSettingsDto> Handle(GetGeneralSettingsQuery request, CancellationToken ct)
    {
        var tenantId = _tenant.TenantId;
        return await _tenants.Query().Where(t => t.Id == tenantId)
            .Select(t => new GeneralSettingsDto { CurrencyCode = t.CurrencyCode, TimeZone = t.TimeZone })
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException(ErrorCodes.Common.Unexpected, "Tenant not found.");
    }
}
