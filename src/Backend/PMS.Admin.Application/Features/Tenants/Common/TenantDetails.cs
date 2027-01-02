using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Common.Tenants;
using PMS.Application.Common.Exceptions;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Tenants.Common;

public static class TenantDetails
{
    /// <summary>One shop's details as the admin sees them (read fresh, after a change too), or 404.</summary>
    public static async Task<TenantDetailDto> DetailAsync(this IQueryable<Tenant> tenants, Guid tenantId, TenantFigures figures, CancellationToken ct)
    {
        var t = await tenants.AcrossTenants()
                    .Where(x => x.Id == tenantId)
                    .Select(x => new
                    {
                        x.Id, x.Name, x.Slug, x.IsActive, x.CreatedAt, x.CurrencyCode, x.TimeZone,
                        x.ContactEmail, x.ContactPhone, x.SuspendedAt, x.SuspendReasonCode,
                    })
                    .FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException(ErrorCodes.Platform.TenantNotFound, "Tenant not found.", ("tenantId", tenantId));

        var f = (await figures.ForAsync([tenantId], ct))[tenantId];
        var lastSale = await figures.LastSaleAtAsync(tenantId, ct);
        var subscription = (await figures.SubscriptionsAsync(new Dictionary<Guid, bool> { [tenantId] = t.IsActive }, ct))[tenantId];
        return new TenantDetailDto(t.Id, t.Name, t.Slug, TenantStates.Of(t.IsActive), t.CreatedAt,
            t.CurrencyCode, t.TimeZone, t.ContactEmail, t.ContactPhone,
            t.IsActive ? null : t.SuspendedAt, t.IsActive ? null : t.SuspendReasonCode,
            f.OwnerName, f.OwnerEmail, f.Branches, f.Users, f.ActiveUsers, f.Products, f.LastSignInAt, lastSale, subscription);
    }
}
