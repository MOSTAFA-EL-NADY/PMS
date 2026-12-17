using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;

namespace PMS.Application.Features.Purchasing.Common;

/// <summary>
/// What every goods receipt does to stock, shared by receiving an order and recording a supplier
/// invoice: each line's units go into the store (opening a stock row the store never had), with a
/// `Receipt` audit row, and the last-received cost becomes the item's cost price. Runs inside the
/// caller's transaction; the caller saves.
/// </summary>
public sealed class ReceiptStockPosting
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<InventoryAuditLog> _audit;
    private readonly IGenericRepository<ProductVariant> _variants;

    public ReceiptStockPosting(
        IGenericRepository<InventoryStock> stock, IGenericRepository<InventoryAuditLog> audit, IGenericRepository<ProductVariant> variants)
    {
        _stock = stock; _audit = audit; _variants = variants;
    }

    public async Task PostAsync(GoodsReceipt receipt, Guid storeId, Guid userId, DateTime utcNow, CancellationToken ct)
    {
        var variantIds = receipt.Lines.Select(l => l.VariantId).ToList();
        var stocks = await _stock.QueryTracked()
            .Where(s => s.StoreId == storeId && variantIds.Contains(s.VariantId))
            .ToDictionaryAsync(s => s.VariantId, ct);
        var variants = await _variants.QueryTracked()
            .Where(v => variantIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, ct);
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

            // Last-received cost becomes the item's cost; the receipt line keeps the history.
            if (variants.TryGetValue(line.VariantId, out var variant))
                variant.CostPrice = line.UnitCost;
        }
    }
}
