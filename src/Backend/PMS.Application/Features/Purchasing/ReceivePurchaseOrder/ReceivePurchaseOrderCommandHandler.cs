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
/// into the order's store with a `Receipt` audit row per item, and each item's cost price set to the
/// cost just received (last-received cost). The order row carries xmin, so two people receiving
/// against it at once can't over-receive — the loser gets 409.
/// </summary>
public class ReceivePurchaseOrderCommandHandler : IRequestHandler<ReceivePurchaseOrderCommand, PurchaseOrderDto>
{
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IGenericRepository<GoodsReceipt> _receipts;
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<InventoryAuditLog> _audit;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<Store> _stores;
    private readonly IUnitOfWork _uow;

    public ReceivePurchaseOrderCommandHandler(
        IGenericRepository<PurchaseOrder> orders, IGenericRepository<GoodsReceipt> receipts,
        IGenericRepository<InventoryStock> stock, IGenericRepository<InventoryAuditLog> audit,
        IGenericRepository<ProductVariant> variants, IGenericRepository<Store> stores, IUnitOfWork uow)
    {
        _orders = orders; _receipts = receipts; _stock = stock; _audit = audit; _variants = variants; _stores = stores; _uow = uow;
    }

    public async Task<PurchaseOrderDto> Handle(ReceivePurchaseOrderCommand command, CancellationToken ct)
    {
        var r = command.Request;

        // Idempotent retry: the same client receipt id never receives the goods twice.
        if (r.Id is { } existingId
            && await _receipts.Query().AnyAsync(x => x.Id == existingId && x.PurchaseOrderId == command.OrderId, ct))
            return (await _orders.Query().FindDtoAsync(command.OrderId, ct))!;

        var items = r.Lines.Select(l => new ReceiptItem(l.LineId, l.Quantity, l.UnitCost)).ToList();

        await _uow.ExecuteInTransactionAsync(async tx =>
        {
            var order = await _orders.QueryTracked().Include(o => o.Lines)
                .FirstOrDefaultAsync(o => o.Id == command.OrderId, tx)
                ?? throw new NotFoundException(ErrorCodes.Purchase.NotFound, "Purchase order not found.");
            await _stores.EnsureActiveStoreAsync(order.StoreId, tx);

            var now = DateTime.UtcNow;
            var receipt = order.Receive(r.Id ?? Guid.CreateVersion7(), command.UserId, r.Note, items, now);
            // Added explicitly: its id is already set, so EF would otherwise take it for an existing row.
            await _receipts.AddAsync(receipt, tx);
            // Saved first, on its own: the order's UPDATE (xmin-checked) takes its row lock before any
            // stock row is touched, so a concurrent receipt waits here and then fails with 409 —
            // instead of racing to insert the same new stock row (a unique-index violation).
            await _uow.SaveChangesAsync(tx);

            var variantIds = receipt.Lines.Select(l => l.VariantId).ToList();
            var stocks = await _stock.QueryTracked()
                .Where(s => s.StoreId == order.StoreId && variantIds.Contains(s.VariantId))
                .ToDictionaryAsync(s => s.VariantId, tx);
            var variants = await _variants.QueryTracked()
                .Where(v => variantIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id, tx);
            var movement = new StockMovement(
                InventoryTransactionType.Receipt, AuditReferenceTypes.GoodsReceipt, receipt.Id, command.UserId, now);

            foreach (var line in receipt.Lines)
            {
                // The store may never have stocked this item.
                if (!stocks.TryGetValue(line.VariantId, out var stock))
                {
                    stock = InventoryStock.Open(line.VariantId, order.StoreId);
                    await _stock.AddAsync(stock, tx);
                }
                await _audit.AddAsync(stock.Add(line.Quantity, movement), tx);

                // Last-received cost becomes the item's cost; the receipt line keeps the history.
                if (variants.TryGetValue(line.VariantId, out var variant))
                    variant.CostPrice = line.UnitCost;
            }

            await _uow.SaveChangesAsync(tx);
            return receipt.Id;
        }, ct);

        return (await _orders.Query().FindDtoAsync(command.OrderId, ct))!;
    }
}
