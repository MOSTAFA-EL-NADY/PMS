using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common;
using PMS.Application.Common.Exceptions;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Tenants.Common;

public static class TenantLookups
{
    /// <summary>The shop (tracked, to change it), or 404 <c>PLATFORM.TENANT_NOT_FOUND</c>.</summary>
    public static async Task<Tenant> FindTrackedAsync(this IQueryable<Tenant> tenants, Guid id, CancellationToken ct)
        => await tenants.AcrossTenants().FirstOrDefaultAsync(t => t.Id == id, ct)
           ?? throw new NotFoundException(ErrorCodes.Platform.TenantNotFound, "Tenant not found.", ("tenantId", id));

    /// <summary>Whether the shop exists; 404 <c>PLATFORM.TENANT_NOT_FOUND</c> if it doesn't.</summary>
    public static async Task EnsureExistsAsync(this IQueryable<Tenant> tenants, Guid id, CancellationToken ct)
    {
        if (!await tenants.AcrossTenants().AnyAsync(t => t.Id == id, ct))
            throw new NotFoundException(ErrorCodes.Platform.TenantNotFound, "Tenant not found.", ("tenantId", id));
    }
}
