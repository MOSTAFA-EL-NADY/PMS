using PMS.Application.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Time;
using PMS.Application.Features.Purchasing.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.RecordPurchasePayment;

/// <summary>
/// Adds a payment and raises the order's paid total in one save. The order row carries xmin, so two
/// people paying the same remaining amount at once can't overpay — the second gets 409.
/// </summary>
public class RecordPurchasePaymentCommandHandler : IRequestHandler<RecordPurchasePaymentCommand, PurchaseOrderDto>
{
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IGenericRepository<PurchaseOrderPayment> _payments;
    private readonly IBusinessTimeZones _zones;
    private readonly IUnitOfWork _uow;

    public RecordPurchasePaymentCommandHandler(
        IGenericRepository<PurchaseOrder> orders, IGenericRepository<PurchaseOrderPayment> payments, IBusinessTimeZones zones, IUnitOfWork uow)
    {
        _orders = orders; _payments = payments; _zones = zones; _uow = uow;
    }

    public async Task<PurchaseOrderDto> Handle(RecordPurchasePaymentCommand command, CancellationToken ct)
    {
        var r = command.Request;

        // Idempotent retry: the same client payment id is never recorded twice.
        if (r.Id is { } existingId
            && await _payments.Query().AnyAsync(p => p.Id == existingId && p.PurchaseOrderId == command.OrderId, ct))
            return (await _orders.Query().FindDtoAsync(command.OrderId, ct))!;

        var order = await _orders.QueryTracked().FirstOrDefaultAsync(o => o.Id == command.OrderId, ct)
            ?? throw new NotFoundException(ErrorCodes.Purchase.NotFound, "Purchase order not found.");

        // "Today" is the calendar day at the order's branch.
        var today = TimeZones.Today(await _zones.ForStoreAsync(order.StoreId, ct));
        if (r.PaidOn is { } paidOn && paidOn > today)
            throw new BusinessRuleException(ErrorCodes.Purchase.PaymentDateInFuture, "The payment date can't be in the future.");

        // The same payment sent twice at the same moment (B08): the second gets the order as the first left it.
        return await _uow.OrExistingAsync(
            async () =>
            {
                var payment = order.RecordPayment(r.Id ?? Guid.CreateVersion7(), r.Amount, r.PaidOn ?? today, r.Note, command.UserId);
                // Added explicitly: its id is already set, so EF would otherwise take it for an existing row.
                await _payments.AddAsync(payment, ct);
                await _uow.SaveChangesAsync(ct);
                return (await _orders.Query().FindDtoAsync(order.Id, ct))!;
            },
            async () => r.Id is { } savedId
                && await _payments.Query().AnyAsync(p => p.Id == savedId && p.PurchaseOrderId == command.OrderId, ct)
                ? await _orders.Query().FindDtoAsync(command.OrderId, ct)
                : null);
    }
}
