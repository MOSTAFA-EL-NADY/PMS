using PMS.Domain.Entities;

namespace PMS.Application.Common.Interfaces;

/// <summary>
/// Writes to a customer's points ledger. Each entry is added (saved with the caller's
/// SaveChanges) and the customer's cached balance and lifetime points move by the same amount in
/// ONE atomic UPDATE — no read-then-write race, so two tills selling to the same customer at once
/// never lose points or get a concurrency error. Call it inside the caller's explicit transaction,
/// so the entry and the balance commit (or roll back) together.
/// </summary>
public interface ILoyaltyLedger
{
    /// <summary>
    /// Records <paramref name="entry"/> and applies it to its customer.
    /// Throws <c>CUSTOMER.NOT_FOUND</c> when the customer is not the current tenant's.
    /// </summary>
    Task PostAsync(LoyaltyTransaction entry, CancellationToken ct = default);
}
