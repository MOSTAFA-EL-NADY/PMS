using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.SalesAndPos.Common;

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

    /// <summary>
    /// The till sells (and searches and scans) at an active branch that isn't a warehouse: a
    /// warehouse holds stock and sends it on, but never sells.
    /// </summary>
    public static async Task EnsureTillStoreAsync(IGenericRepository<Store> stores, Guid storeId, CancellationToken ct)
    {
        await EnsureSellingStoreAsync(stores, storeId, ct);
        if (await stores.Query().AnyAsync(s => s.Id == storeId && s.IsWarehouse, ct))
            throw new BusinessRuleException(ErrorCodes.Store.WarehouseCannotSell, "A warehouse can't sell.");
    }
}
