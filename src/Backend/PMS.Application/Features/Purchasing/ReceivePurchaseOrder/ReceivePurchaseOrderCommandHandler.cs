using PMS.Application.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Purchasing.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.ReceivePurchaseOrder;

/// <summary>
/// Receives goods in ONE explicit transaction: the receipt and its lines (rules in
/// <see cref="PurchaseOrder.Receive"/>), the order's received quantities, total and status, stock
/// into the order's store with a `Receipt` audit row per item, and each item's cost price moved to
/// the weighted average of the stock on hand and the units just received. The order row carries xmin, so two people receiving
/// against it at once can't over-receive — the loser gets 409.
/// </summary>
public class ReceivePurchaseOrderCommandHandler : IRequestHandler<ReceivePurchaseOrderCommand, PurchaseOrderDto>
{
    private readonly IBranchStockLock _branchLock;
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IGenericRepository<GoodsReceipt> _receipts;
    private readonly IGenericRepository<Store> _stores;
    private readonly ReceiptStockPosting _posting;
    private readonly IUnitOfWork _uow;

    public ReceivePurchaseOrderCommandHandler(
        IGenericRepository<PurchaseOrder> orders, IGenericRepository<GoodsReceipt> receipts,
        IGenericRepository<Store> stores, ReceiptStockPosting posting, IUnitOfWork uow, IBranchStockLock branchLock)
    {
        _branchLock = branchLock;
        _orders = orders; _receipts = receipts; _stores = stores; _posting = posting; _uow = uow;
    }

    public async Task<PurchaseOrderDto> Handle(ReceivePurchaseOrderCommand command, CancellationToken ct)
    {
        var r = command.Request;

        // Idempotent retry: the same client receipt id never receives the goods twice.
        if (r.Id is { } existingId
            && await _receipts.Query().AnyAsync(x => x.Id == existingId && x.PurchaseOrderId == command.OrderId, ct))
            return (await _orders.Query().FindDtoAsync(command.OrderId, ct))!;

        var items = r.Lines.Select(l => new ReceiptItem(l.LineId, l.Quantity, l.UnitCost)).ToList();

        // The same receipt sent twice at the same moment (B08): the second gets the order as the first left it.
        return await _uow.OrExistingAsync(
            async () =>
            {
                await _uow.ExecuteInTransactionAsync(async tx =>
                {
                    var order = await _orders.QueryTracked().Include(o => o.Lines)
                        .FirstOrDefaultAsync(o => o.Id == command.OrderId, tx)
                        ?? throw new NotFoundException(ErrorCodes.Purchase.NotFound, "Purchase order not found.");
                    await _stores.EnsureActiveStoreAsync(order.StoreId, tx);
                    // First, before anything is saved: the branch's other stock changes wait (see IBranchStockLock).
                    await _branchLock.LockAsync([order.StoreId], tx);

                    var now = DateTime.UtcNow;
                    var receipt = order.Receive(r.Id ?? Guid.CreateVersion7(), command.UserId, r.Note, items, now);
                    // Added explicitly: its id is already set, so EF would otherwise take it for an existing row.
                    await _receipts.AddAsync(receipt, tx);
                    // Saved first, on its own: the order's UPDATE (xmin-checked) takes its row lock before any
                    // stock row is touched, so a concurrent receipt waits here and then fails with 409 —
                    // instead of racing to insert the same new stock row (a unique-index violation).
                    await _uow.SaveChangesAsync(tx);

                    await _posting.PostAsync(receipt, order.StoreId, command.UserId, now, tx);

                    await _uow.SaveChangesAsync(tx);
                    return receipt.Id;
                }, ct);
                return (await _orders.Query().FindDtoAsync(command.OrderId, ct))!;
            },
            async () => r.Id is { } savedId
                && await _receipts.Query().AnyAsync(x => x.Id == savedId && x.PurchaseOrderId == command.OrderId, ct)
                ? await _orders.Query().FindDtoAsync(command.OrderId, ct)
                : null);
    }
}
