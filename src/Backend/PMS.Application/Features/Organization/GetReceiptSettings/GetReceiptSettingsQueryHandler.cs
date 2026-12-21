using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Organization.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.GetReceiptSettings;

public class GetReceiptSettingsQueryHandler : IRequestHandler<GetReceiptSettingsQuery, ReceiptSettingsDto>
{
    private readonly IGenericRepository<ReceiptSettings> _settings;
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly ITenantContext _tenant;

    public GetReceiptSettingsQueryHandler(IGenericRepository<ReceiptSettings> settings, IGenericRepository<Tenant> tenants, ITenantContext tenant)
    {
        _settings = settings; _tenants = tenants; _tenant = tenant;
    }

    public async Task<ReceiptSettingsDto> Handle(GetReceiptSettingsQuery request, CancellationToken ct)
    {
        var tenantId = _tenant.TenantId;
        var phone = await _tenants.Query().Where(t => t.Id == tenantId).Select(t => t.ContactPhone).FirstOrDefaultAsync(ct);
        return (await _settings.Query().GetOrDefaultAsync(ct)).ToDto(phone);
    }
}
