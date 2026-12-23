using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Inventory;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;

namespace PMS.Application.Features.Purchasing.Common;

/// <summary>
/// What every goods receipt does to stock, shared by receiving an order and recording a supplier
/// invoice: each line's units go into the store (opening a stock row the store never had), with a
/// `Receipt` audit row, and the item's cost price moves to the weighted average of what was on hand
/// and what just arrived (<see cref="InventoryCostAveraging"/>). Runs inside the caller's
/// transaction, before any stock of this receipt is saved; the caller saves.
/// </summary>
public sealed class ReceiptStockPosting
{
    private readonly IBranchStockLock _branchLock;
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<InventoryAuditLog> _audit;
    private readonly InventoryCostAveraging _costs;

    public ReceiptStockPosting(
        IGenericRepository<InventoryStock> stock, IGenericRepository<InventoryAuditLog> audit, InventoryCostAveraging costs, IBranchStockLock branchLock)
    {
        _branchLock = branchLock;
        _stock = stock; _audit = audit; _costs = costs;
    }

    public async Task PostAsync(GoodsReceipt receipt, Guid storeId, Guid userId, DateTime utcNow, CancellationToken ct)
    {
        // The callers lock the branch as their first step; locking again here keeps a new caller safe.
        await _branchLock.LockAsync([storeId], ct);
        var variantIds = receipt.Lines.Select(l => l.VariantId).ToList();
        var stocks = await _stock.QueryTracked()
            .Where(s => s.StoreId == storeId && variantIds.Contains(s.VariantId))
            .ToDictionaryAsync(s => s.VariantId, ct);
        // Costs first: the average needs the on-hand quantity from before these units arrive.
        await _costs.ApplyAsync(
            receipt.Lines.Select(l => new CostInflow(l.VariantId, l.Quantity, l.UnitCost)).ToList(), ct);
        var movement = new StockMovement(
            InventoryTransactionType.Receipt, AuditReferenceTypes.GoodsReceipt, receipt.Id, userId, utcNow);

        foreach (var line in receipt.Lines)
        {
            // The store may never have stocked this item.
            if (!stocks.TryGetValue(line.VariantId, out var stock))
            {
                stock = InventoryStock.Open(line.VariantId, storeId);
                await _stock.AddAsync(stock, ct);
            }
            await _audit.AddAsync(stock.Add(line.Quantity, movement), ct);
        }
    }
}
