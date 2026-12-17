namespace PMS.Application.Common.Interfaces;

/// <summary>
/// Issues the next sequential receipt number of a store (see <c>SalesOrder.ReceiptNumber</c>), and
/// its next return number (<c>SalesReturn.ReturnNumber</c>) — two counters on the store row — and
/// the tenant's next purchase order number (<c>PurchaseOrder.PoNumber</c>).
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

    /// <summary>
    /// The current tenant's next purchase order number (a counter on the tenant row, numbered
    /// the same way). Call inside the order's transaction.
    /// </summary>
    Task<long> NextPurchaseOrderAsync(CancellationToken ct = default);

    /// <summary>
    /// The current tenant's next internal barcode sequence (a counter on the tenant row). Runs on
    /// its own: the number is used up whether or not a product is ever saved with it.
    /// </summary>
    Task<long> NextInternalBarcodeAsync(CancellationToken ct = default);
}
