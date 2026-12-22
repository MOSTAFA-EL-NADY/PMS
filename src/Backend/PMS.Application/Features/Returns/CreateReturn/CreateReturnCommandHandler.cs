using PMS.Application.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Inventory;
using PMS.Application.Common.Loyalty;
using PMS.Application.Common.Security;
using PMS.Application.Features.Returns.Common;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Returns.CreateReturn;

/// <summary>
/// Takes items back in ONE explicit transaction: the return and its lines (refund worked out by
/// <see cref="SalesOrder.Return"/>), the store's next return number, the sale's new status and
/// refunded total, and — for lines marked restock — stock back into the returning store with a
/// `Return` audit row; those units come back at the cost they were sold at, which moves the item's
/// weighted-average cost (<see cref="InventoryCostAveraging"/>). The sale row carries xmin, so two tills returning against it at once can't
/// over-return a line (the loser gets 409). The sale's customer, if any, loses the share of the
/// sale's points the refunds now cover. The refund itself is recorded only: there is no
/// payment gateway to send it through yet.
/// </summary>
public class CreateReturnCommandHandler : IRequestHandler<CreateReturnCommand, ReturnDto>
{
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<SalesReturn> _returns;
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<InventoryAuditLog> _audit;
    private readonly IGenericRepository<Store> _stores;
    private readonly IGenericRepository<PosSettings> _posSettings;
    private readonly IReceiptNumberAllocator _numbers;
    private readonly SaleLoyalty _loyalty;
    private readonly InventoryCostAveraging _costs;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserPermissions _permissions;

    public CreateReturnCommandHandler(
        IGenericRepository<SalesOrder> orders, IGenericRepository<SalesReturn> returns,
        IGenericRepository<InventoryStock> stock, IGenericRepository<InventoryAuditLog> audit,
        IGenericRepository<Store> stores, IGenericRepository<PosSettings> posSettings, IReceiptNumberAllocator numbers, SaleLoyalty loyalty,
        InventoryCostAveraging costs, IUnitOfWork uow, ICurrentUserPermissions permissions)
    {
        _orders = orders; _returns = returns; _stock = stock; _audit = audit;
        _stores = stores; _posSettings = posSettings; _numbers = numbers; _loyalty = loyalty; _costs = costs; _uow = uow;
        _permissions = permissions;
    }

    public async Task<ReturnDto> Handle(CreateReturnCommand command, CancellationToken ct)
    {
        var r = command.Request;

        // Idempotent retry: the same client return id never refunds twice.
        if (r.Id is { } existingId && await _returns.Query().AnyAsync(x => x.Id == existingId, ct))
            return (await _returns.Query().FindDtoAsync(existingId, ct))!;

        await PosStores.EnsureSellingStoreAsync(_stores, r.StoreId, ct);
        // Taking goods back and paying money out is the till's work, so a cashier does it at their
        // own branch only, as for a sale or collecting a balance (403 AUTH.STORE_NOT_ALLOWED).
        SaleRights.Of(await _permissions.GetAccessAsync(ct)).EnsureStore(r.StoreId);

        // Codes were checked by the validator.
        ReturnCodes.TryParse<ReturnReason>(r.Reason, out var reason);
        PaymentMethodCodes.TryParse(r.RefundMethod, out var refundMethod);
        // Money goes back only a way the business still uses (cash always is).
        (await _posSettings.Query().GetRulesAsync(ct)).EnsureAccepts(refundMethod);
        var items = r.Lines.Select(l =>
        {
            ReturnCodes.TryParse<ReturnCondition>(l.Condition, out var condition);
            return new ReturnItem(l.OrderLineId, l.Quantity, condition, l.Restock);
        }).ToList();

        return await _uow.OrExistingAsync(async () =>
        {
            var returnId = await _uow.ExecuteInTransactionAsync(async tx =>
            {
                var order = await _orders.QueryTracked()
                    .Include(o => o.Lines)
                    .Include(o => o.Returns).ThenInclude(x => x.Lines)
                    .FirstOrDefaultAsync(o => o.Id == r.OrderId, tx)
                    ?? throw new NotFoundException(ErrorCodes.Sale.NotFound, "Sale not found.");

                var now = DateTime.UtcNow;
                var salesReturn = order.Return(
                    r.Id ?? Guid.CreateVersion7(), r.StoreId, command.UserId, reason, r.Note, refundMethod, items, now);
                // Added explicitly: its id is already set, so EF would otherwise take it for an existing row.
                await _returns.AddAsync(salesReturn, tx);
                salesReturn.ReturnNumber = await _numbers.NextReturnAsync(r.StoreId, tx);

                var restock = salesReturn.Lines.Where(l => l.Restock)
                    .GroupBy(l => l.VariantId)
                    .Select(g => (VariantId: g.Key, Quantity: g.Sum(l => l.Quantity)))
                    .ToList();
                if (restock.Count > 0)
                {
                    // Back at the cost each unit was sold at, before the stock moves (see InventoryCostAveraging).
                    var soldCost = order.Lines.ToDictionary(l => l.Id, l => l.UnitCost);
                    await _costs.ApplyAsync(salesReturn.Lines.Where(l => l.Restock)
                        .Select(l => new CostInflow(l.VariantId, l.Quantity, soldCost.GetValueOrDefault(l.OriginalLineId)))
                        .ToList(), tx);

                    var variantIds = restock.Select(x => x.VariantId).ToList();
                    var stocks = await _stock.QueryTracked()
                        .Where(s => s.StoreId == r.StoreId && variantIds.Contains(s.VariantId))
                        .ToDictionaryAsync(s => s.VariantId, tx);
                    var movement = new StockMovement(
                        InventoryTransactionType.Return, AuditReferenceTypes.SalesReturn, salesReturn.Id, command.UserId, now,
                        ReturnCodes.ToCode(reason));

                    foreach (var (variantId, quantity) in restock)
                    {
                        // The returning store may never have stocked this item.
                        if (!stocks.TryGetValue(variantId, out var stock))
                        {
                            stock = InventoryStock.Open(variantId, r.StoreId);
                            await _stock.AddAsync(stock, tx);
                        }
                        await _audit.AddAsync(stock.Add(quantity, movement), tx);
                    }
                }

                await _loyalty.ReverseReturnAsync(order, salesReturn, command.UserId, tx);
                await _uow.SaveChangesAsync(tx);
                return salesReturn.Id;
            }, ct);

            return (await _returns.Query().FindDtoAsync(returnId, ct))!;
        },
        // The same id sent twice at once: the other request took the return, so this one answers with it.
        async () => r.Id is { } sameId && await _returns.Query().AnyAsync(x => x.Id == sameId, ct)
            ? await _returns.Query().FindDtoAsync(sameId, ct)
            : null);
    }
}
