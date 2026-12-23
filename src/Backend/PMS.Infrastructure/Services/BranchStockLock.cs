using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Infrastructure.Persistence;

namespace PMS.Infrastructure.Services;

/// <summary>
/// Row locks on <c>Stores</c> (<c>SELECT … FOR NO KEY UPDATE</c>): the lock an <c>UPDATE</c> of the
/// receipt counters takes, so it queues behind a sale and a sale queues behind it. Not
/// <c>FOR UPDATE</c>: that one also waits for every row that merely points at the branch (a new
/// receipt, stock or audit row takes a key-share lock on it), and two deliveries deadlocked on it.
/// </summary>
public class BranchStockLock : IBranchStockLock
{
    private readonly ApplicationDbContext _db;

    public BranchStockLock(ApplicationDbContext db) => _db = db;

    public async Task LockAsync(IReadOnlyCollection<Guid> storeIds, CancellationToken ct)
    {
        if (storeIds.Count == 0) return;
        var tenantId = _db.CurrentTenantId;
        var ids = storeIds.Distinct().ToArray();
        // ToListAsync, not FirstAsync: EF must not wrap a locking SELECT in a composed query.
        await _db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "Stores"
            WHERE "TenantID" = {tenantId} AND "Id" = ANY({ids})
            ORDER BY "Id"
            FOR NO KEY UPDATE
            """).ToListAsync(ct);
    }
}
