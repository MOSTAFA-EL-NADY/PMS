using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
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
/// store's stock with a `Void` audit row, and the order is kept (status Voided, who, when, why).
/// Both the order and the stock rows carry xmin, so two tills voiding at once can't restock twice.
/// Money handed back is outside the system: there is no payment gateway to refund through yet.
/// </summary>
public class VoidSaleCommandHandler : IRequestHandler<VoidSaleCommand, SalesOrderDto>
{
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<InventoryAuditLog> _audit;
    private readonly IUnitOfWork _uow;

    public VoidSaleCommandHandler(
        IGenericRepository<SalesOrder> orders, IGenericRepository<InventoryStock> stock,
        IGenericRepository<InventoryAuditLog> audit, IUnitOfWork uow)
    {
        _orders = orders; _stock = stock; _audit = audit; _uow = uow;
    }

    public async Task<SalesOrderDto> Handle(VoidSaleCommand command, CancellationToken ct)
    {
        await _uow.ExecuteInTransactionAsync(async tx =>
        {
            var order = await _orders.QueryTracked()
                .Include(o => o.Lines)
                .FirstOrDefaultAsync(o => o.Id == command.OrderId, tx)
                ?? throw new NotFoundException(ErrorCodes.Sale.NotFound, "Sale not found.");

            var now = DateTime.UtcNow;
            if (order.Status != OrderStatus.Completed)
                throw new BusinessRuleException(ErrorCodes.Sale.NotVoidable,
                    $"Only a completed sale can be voided (this one is {order.Status}).",
                    ("status", order.Status.ToString()));
            if (SaleVoiding.VoidableUntil(order.Status, order.TransactionDateTime, now) is null)
                throw new BusinessRuleException(ErrorCodes.Sale.VoidWindowExpired,
                    $"A sale can only be voided within {SaleVoiding.WindowHours} hours.",
                    ("hours", SaleVoiding.WindowHours));

            var variantIds = order.Lines.Select(l => l.VariantId).Distinct().ToList();
            var stocks = await _stock.QueryTracked()
                .Where(s => s.StoreId == order.StoreId && variantIds.Contains(s.VariantId))
                .ToDictionaryAsync(s => s.VariantId, tx);

            foreach (var line in order.Lines)
            {
                // The stock row existed at sale time; recreate it only if it has since gone.
                if (!stocks.TryGetValue(line.VariantId, out var stock))
                {
                    stock = new InventoryStock { VariantId = line.VariantId, StoreId = order.StoreId };
                    await _stock.AddAsync(stock, tx);
                    stocks[line.VariantId] = stock;
                }

                stock.QuantityOnHand += line.Quantity;
                await _audit.AddAsync(new InventoryAuditLog
                {
                    VariantId = line.VariantId,
                    StoreId = order.StoreId,
                    TransactionType = InventoryTransactionType.Void,
                    QuantityChange = line.Quantity,
                    BalanceAfter = stock.QuantityOnHand,
                    ReferenceType = AuditReferenceTypes.SalesOrder,
                    ReferenceId = order.Id,
                    UserId = command.UserId,
                    Timestamp = now
                }, tx);
            }

            order.Status = OrderStatus.Voided;
            order.VoidedAt = now;
            order.VoidedByUserId = command.UserId;
            order.VoidReason = command.Request.Reason.Trim();

            await _uow.SaveChangesAsync(tx);
            return order.Id;
        }, ct);

        return (await _orders.Query().FindDtoAsync(command.OrderId, ct))!;
    }
}
