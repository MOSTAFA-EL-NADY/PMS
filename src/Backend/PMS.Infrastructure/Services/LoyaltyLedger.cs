using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;

namespace PMS.Infrastructure.Services;

/// <summary>
/// Adds the ledger entry (saved by the caller) and moves the customer's cached totals with one
/// atomic <c>UPDATE</c> — the row lock it takes serializes two sales for the same customer until
/// their transactions end, so no point is ever lost and no till gets a concurrency error.
/// </summary>
public class LoyaltyLedger : ILoyaltyLedger
{
    private readonly ApplicationDbContext _db;

    public LoyaltyLedger(ApplicationDbContext db) => _db = db;

    public async Task PostAsync(LoyaltyTransaction entry, CancellationToken ct = default)
    {
        var tenantId = _db.CurrentTenantId;
        var lifetime = LoyaltyTransaction.CountsTowardTier(entry.Type) ? entry.Points : 0;
        var now = DateTime.UtcNow;

        var updated = await _db.Database.ExecuteSqlAsync($"""
            UPDATE "Customers"
            SET "LoyaltyPoints" = "LoyaltyPoints" + {entry.Points},
                "LifetimePoints" = "LifetimePoints" + {lifetime},
                "UpdatedAt" = {now}
            WHERE "TenantID" = {tenantId} AND "Id" = {entry.CustomerId}
            """, ct);
        if (updated != 1)
            throw new NotFoundException(ErrorCodes.Customer.NotFound, "Customer not found.");

        // Added explicitly: its id may already be set (idempotent adjustments).
        await _db.LoyaltyTransactions.AddAsync(entry, ct);
    }
}
