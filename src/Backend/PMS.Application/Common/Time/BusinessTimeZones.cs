using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;

namespace PMS.Application.Common.Time;

/// <inheritdoc />
public class BusinessTimeZones : IBusinessTimeZones
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly IGenericRepository<Store> _stores;
    private readonly ITenantContext _tenant;
    private string? _tenantZone;

    public BusinessTimeZones(IGenericRepository<Tenant> tenants, IGenericRepository<Store> stores, ITenantContext tenant)
    {
        _tenants = tenants; _stores = stores; _tenant = tenant;
    }

    public async Task<string> TenantAsync(CancellationToken ct)
    {
        if (_tenantZone is not null) return _tenantZone;
        var tenantId = _tenant.TenantId;
        _tenantZone = await _tenants.Query().Where(t => t.Id == tenantId).Select(t => t.TimeZone).FirstOrDefaultAsync(ct)
            ?? TimeZones.Default;
        return _tenantZone;
    }

    public async Task<string> ForStoreAsync(Guid? storeId, CancellationToken ct)
    {
        if (storeId is { } id)
        {
            // The tenant query filter hides other tenants' branches, so a foreign id falls back too.
            var zone = await _stores.Query().Where(s => s.Id == id).Select(s => s.TimeZone).FirstOrDefaultAsync(ct);
            if (zone is not null) return zone;
        }
        return await TenantAsync(ct);
    }
}
