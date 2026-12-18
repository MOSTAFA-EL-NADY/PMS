using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Purchasing.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.RecordPurchaseInvoice;

/// <summary>
/// A supplier's invoice for goods already in hand, in ONE explicit transaction: the purchase order
/// (next PO number), sent and received in full (<see cref="PurchaseOrder.ReceiveInFull"/>), stock
/// into the store with a `Receipt` audit row per item, and the last-received cost as each item's
/// cost price. What is owed to the supplier follows from the received order, as for any order.
/// The supplier's invoice number is unique per supplier (<c>PURCHASE.INVOICE_NUMBER_TAKEN</c>).
/// New selling prices chosen on the invoice are applied in the same transaction.
/// Retrying with the same request id returns the order unchanged.
/// </summary>
public class RecordPurchaseInvoiceCommandHandler : IRequestHandler<RecordPurchaseInvoiceCommand, PurchaseOrderDto>
{
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IGenericRepository<GoodsReceipt> _receipts;
    private readonly IGenericRepository<Supplier> _suppliers;
    private readonly IGenericRepository<Store> _stores;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IReceiptNumberAllocator _numbers;
    private readonly ReceiptStockPosting _posting;
    private readonly IUnitOfWork _uow;

    public RecordPurchaseInvoiceCommandHandler(
        IGenericRepository<PurchaseOrder> orders, IGenericRepository<GoodsReceipt> receipts,
        IGenericRepository<Supplier> suppliers, IGenericRepository<Store> stores,
        IGenericRepository<ProductVariant> variants, IReceiptNumberAllocator numbers,
        ReceiptStockPosting posting, IUnitOfWork uow)
    {
        _orders = orders; _receipts = receipts; _suppliers = suppliers; _stores = stores;
        _variants = variants; _numbers = numbers; _posting = posting; _uow = uow;
    }

    public async Task<PurchaseOrderDto> Handle(RecordPurchaseInvoiceCommand command, CancellationToken ct)
    {
        var r = command.Request;

        // Idempotent retry: the same client id never records the invoice twice.
        if (r.Id is { } existingId && await _orders.Query().AnyAsync(o => o.Id == existingId, ct))
            return (await _orders.Query().FindDtoAsync(existingId, ct))!;

        await _suppliers.EnsureActiveSupplierAsync(r.SupplierId, ct);
        await _stores.EnsureActiveStoreAsync(r.StoreId, ct);
        var lines = await _variants.ResolveLinesAsync(r.Lines, ct);

        var invoiceNumber = string.IsNullOrWhiteSpace(r.SupplierInvoiceNumber) ? null : r.SupplierInvoiceNumber.Trim();
        if (invoiceNumber is not null
            && await _orders.Query().AnyAsync(o => o.SupplierId == r.SupplierId && o.SupplierInvoiceNumber == invoiceNumber, ct))
            throw new BusinessRuleException(ErrorCodes.Purchase.InvoiceNumberTaken,
                $"Invoice '{invoiceNumber}' from this supplier is already recorded.", ("number", invoiceNumber));

        var orderId = await _uow.ExecuteInTransactionAsync(async tx =>
        {
            var now = DateTime.UtcNow;
            var order = new PurchaseOrder { CreatedByUserId = command.UserId };
            if (r.Id is { } id) order.Id = id;
            order.SetDetails(r.SupplierId, r.StoreId, expectedDate: null, r.Notes);
            order.SetLines(lines);
            var receipt = order.ReceiveInFull(Guid.CreateVersion7(), command.UserId, invoiceNumber, now);
            await _orders.AddAsync(order, tx);
            order.PoNumber = await _numbers.NextPurchaseOrderAsync(tx);
            // Added explicitly: its id is already set, so EF would otherwise take it for an existing row.
            await _receipts.AddAsync(receipt, tx);
            await _posting.PostAsync(receipt, order.StoreId, command.UserId, now, tx);
            await ApplyPriceUpdatesAsync(r.PriceUpdates, tx);
            await _uow.SaveChangesAsync(tx);
            return order.Id;
        }, ct);

        return (await _orders.Query().FindDtoAsync(orderId, ct))!;
    }

    /// <summary>New selling prices the user chose on the invoice (validated to be items on it).</summary>
    private async Task ApplyPriceUpdatesAsync(List<PriceUpdateRequest> updates, CancellationToken ct)
    {
        if (updates.Count == 0) return;
        var ids = updates.Select(u => u.VariantId).ToList();
        var variants = await _variants.QueryTracked().Where(v => ids.Contains(v.Id)).ToDictionaryAsync(v => v.Id, ct);
        foreach (var update in updates)
            if (variants.TryGetValue(update.VariantId, out var variant))
                variant.SellingPrice = update.SellingPrice;
    }
}
