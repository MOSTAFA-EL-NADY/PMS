using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Inventory;
using PMS.Application.Common.Loyalty;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.Domain.Common;

namespace PMS.Application.Features.SalesAndPos.VoidSale;

/// <summary>
/// Voids a completed sale in ONE explicit transaction: every line's quantity goes back to the
/// store's stock with a `Void` audit row (at the cost it was sold at, which moves the item's
/// weighted-average cost — see <see cref="InventoryCostAveraging"/>), and the order is kept (status Voided, who, when, why).
/// Both the order and the stock rows carry xmin, so two tills voiding at once can't restock twice.
/// The customer, if any, loses every point the sale earned.
/// Money handed back is outside the system: there is no payment gateway to refund through yet.
/// </summary>
public class VoidSaleCommandHandler : IRequestHandler<VoidSaleCommand, SalesOrderDto>
{
    private readonly IBranchStockLock _branchLock;
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<InventoryAuditLog> _audit;
    private readonly SaleLoyalty _loyalty;
    private readonly InventoryCostAveraging _costs;
    private readonly IUnitOfWork _uow;

    public VoidSaleCommandHandler(
        IGenericRepository<SalesOrder> orders, IGenericRepository<InventoryStock> stock,
        IGenericRepository<InventoryAuditLog> audit, SaleLoyalty loyalty, InventoryCostAveraging costs, IUnitOfWork uow, IBranchStockLock branchLock)
    {
        _branchLock = branchLock;
        _orders = orders; _stock = stock; _audit = audit; _loyalty = loyalty; _costs = costs; _uow = uow;
    }

    public async Task<SalesOrderDto> Handle(VoidSaleCommand command, CancellationToken ct)
    {
        await _uow.ExecuteInTransactionAsync(async tx =>
        {
            var order = await _orders.QueryTracked()
                .Include(o => o.Lines)
                .FirstOrDefaultAsync(o => o.Id == command.OrderId, tx)
                ?? throw new NotFoundException(ErrorCodes.Sale.NotFound, "Sale not found.");

            // Before the stock is read: the branch's other stock changes wait, so this save never
            // loses the optimistic check to a sale at the same moment (see IBranchStockLock).
            await _branchLock.LockAsync([order.StoreId], tx);

            var now = DateTime.UtcNow;
            order.Void(command.UserId, command.Request.Reason, now);

            // Back at the cost each unit was sold at, before the stock moves (see InventoryCostAveraging).
            await _costs.ApplyAsync(order.Lines.Select(l => new CostInflow(l.VariantId, l.Quantity, l.UnitCost)).ToList(), tx);

            var variantIds = order.Lines.Select(l => l.VariantId).Distinct().ToList();
            var stocks = await _stock.QueryTracked()
                .Where(s => s.StoreId == order.StoreId && variantIds.Contains(s.VariantId))
                .ToDictionaryAsync(s => s.VariantId, tx);
            var movement = new StockMovement(
                InventoryTransactionType.Void, AuditReferenceTypes.SalesOrder, order.Id, command.UserId, now);

            foreach (var line in order.Lines)
            {
                // The stock row existed at sale time; recreate it only if it has since gone.
                if (!stocks.TryGetValue(line.VariantId, out var stock))
                {
                    stock = InventoryStock.Open(line.VariantId, order.StoreId);
                    await _stock.AddAsync(stock, tx);
                    stocks[line.VariantId] = stock;
                }
                await _audit.AddAsync(stock.Add(line.Quantity, movement), tx);
            }

            await _loyalty.ReverseVoidAsync(order, command.UserId, tx);
            await _uow.SaveChangesAsync(tx);
            return order.Id;
        }, ct);

        return (await _orders.Query().FindDtoAsync(command.OrderId, await _loyalty.IsEnabledAsync(ct), ct))!;
    }
}
