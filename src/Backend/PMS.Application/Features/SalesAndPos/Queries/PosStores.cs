using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.SalesAndPos.Queries;

internal static class PosStores
{
    /// <summary>
    /// The POS sells from an active store of the current tenant. The tenant filter hides other
    /// tenants' stores, so a foreign id is simply "not found".
    /// </summary>
    public static async Task EnsureSellingStoreAsync(IGenericRepository<Store> stores, Guid storeId, CancellationToken ct)
    {
        if (!await stores.Query().AnyAsync(s => s.Id == storeId && s.IsActive, ct))
            throw new NotFoundException(ErrorCodes.Store.NotFound, "Store not found or inactive.");
    }
}
