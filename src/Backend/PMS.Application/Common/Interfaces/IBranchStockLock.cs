namespace PMS.Application.Common.Interfaces;

/// <summary>
/// Serializes the stock changes of a branch. Call inside the transaction as its first step, before
/// saving anything and before reading the stock rows it changes: the call holds the branch's row until the transaction ends, so another sale,
/// return, void, adjustment, transfer or delivery at the branch waits here and then reads the stock
/// as this one left it, instead of reading the same stock and losing its save to the optimistic
/// check (409 <c>COMMON.CONCURRENCY_CONFLICT</c>, regression B05). A sale's receipt number and a
/// return's number take the same row lock.
/// </summary>
public interface IBranchStockLock
{
    /// <summary>Locks the branches' rows, in id order (so two transfers between the same branches can't deadlock).</summary>
    Task LockAsync(IReadOnlyCollection<Guid> storeIds, CancellationToken ct);
}
