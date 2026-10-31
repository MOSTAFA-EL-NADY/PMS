namespace PMS.Application.Common.Interfaces;

/// <summary>
/// Issues the next sequential receipt number of a store (see <c>SalesOrder.ReceiptNumber</c>), and
/// its next return number (<c>SalesReturn.ReturnNumber</c>) — two counters on the store row.
/// </summary>
public interface IReceiptNumberAllocator
{
    /// <summary>
    /// Increments the store's counter and returns the new value. Call inside the sale's
    /// transaction: the store row stays locked until commit, so concurrent sales at the same store
    /// get consecutive numbers and a rolled-back sale gives its number back.
    /// </summary>
    Task<long> NextAsync(Guid storeId, CancellationToken ct = default);

    /// <summary>The same, for the store's return numbers. Call inside the return's transaction.</summary>
    Task<long> NextReturnAsync(Guid storeId, CancellationToken ct = default);
}
