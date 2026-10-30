using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Infrastructure.Persistence;

namespace PMS.Infrastructure.Services;

/// <summary>
/// One atomic <c>UPDATE … RETURNING</c> on the store row — no read-then-write race, and the row
/// lock serializes receipt numbering per store until the sale's transaction ends.
/// </summary>
public class ReceiptNumberAllocator : IReceiptNumberAllocator
{
    private readonly ApplicationDbContext _db;

    public ReceiptNumberAllocator(ApplicationDbContext db) => _db = db;

    public async Task<long> NextAsync(Guid storeId, CancellationToken ct = default)
    {
        var tenantId = _db.CurrentTenantId;
        // ToListAsync, not FirstAsync: EF must not wrap an UPDATE in a composed SELECT.
        var numbers = await _db.Database.SqlQuery<long>($"""
            UPDATE "Stores" SET "LastReceiptNumber" = "LastReceiptNumber" + 1
            WHERE "TenantID" = {tenantId} AND "Id" = {storeId}
            RETURNING "LastReceiptNumber" AS "Value"
            """).ToListAsync(ct);

        return numbers.Count == 1
            ? numbers[0]
            : throw new InvalidOperationException($"Store {storeId} not found for tenant {tenantId}.");
    }
}
