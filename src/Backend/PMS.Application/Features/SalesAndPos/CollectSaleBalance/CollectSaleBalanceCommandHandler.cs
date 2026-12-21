using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Loyalty;
using PMS.Application.Common.Security;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.CollectSaleBalance;

/// <summary>
/// Takes the rest of a sale paid in part (docs/partial-payment-plan.md), in ONE explicit transaction:
/// a payment of the whole amount still owed (dated now, so the day's takings show it), the sale paid in
/// full, and the loyalty points that money earns. A cashier collects at their own branch only
/// (403 <c>AUTH.STORE_NOT_ALLOWED</c>). The sale row carries xmin, so two tills collecting — or a
/// return landing — at the same moment can't both go through (409).
/// </summary>
public class CollectSaleBalanceCommandHandler : IRequestHandler<CollectSaleBalanceCommand, SalesOrderDto>
{
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly IGenericRepository<Payment> _payments;
    private readonly ICurrentUserPermissions _permissions;
    private readonly IGenericRepository<PosSettings> _posSettings;
    private readonly SaleLoyalty _loyalty;
    private readonly IUnitOfWork _uow;

    public CollectSaleBalanceCommandHandler(
        IGenericRepository<SalesOrder> orders, IGenericRepository<Payment> payments,
        ICurrentUserPermissions permissions, IGenericRepository<PosSettings> posSettings, SaleLoyalty loyalty, IUnitOfWork uow)
    {
        _orders = orders; _payments = payments; _permissions = permissions; _posSettings = posSettings; _loyalty = loyalty; _uow = uow;
    }

    public async Task<SalesOrderDto> Handle(CollectSaleBalanceCommand command, CancellationToken ct)
    {
        var r = command.Request;
        PaymentMethodCodes.TryParse(r.Method, out var method); // validated already
        var rights = SaleRights.Of(await _permissions.GetAccessAsync(ct));
        (await _posSettings.Query().GetRulesAsync(ct)).EnsureAccepts(method);

        await _uow.ExecuteInTransactionAsync(async tx =>
        {
            var order = await _orders.QueryTracked()
                .FirstOrDefaultAsync(o => o.Id == command.OrderId, tx)
                ?? throw new NotFoundException(ErrorCodes.Sale.NotFound, "Sale not found.");
            rights.EnsureStore(order.StoreId);

            var payment = order.CollectBalance(method, r.TenderedAmount, r.Reference, command.UserId, DateTime.UtcNow);
            // Added explicitly: its id is already set, so EF would otherwise take it for an existing row.
            await _payments.AddAsync(payment, tx);
            await _loyalty.EarnCollectedAsync(order, payment, command.UserId, tx);
            await _uow.SaveChangesAsync(tx);
            return order.Id;
        }, ct);

        return (await _orders.Query().FindDtoAsync(command.OrderId, await _loyalty.IsEnabledAsync(ct), ct))!;
    }
}
