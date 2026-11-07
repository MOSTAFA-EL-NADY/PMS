using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Purchasing.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.RemovePurchasePayment;

public class RemovePurchasePaymentCommandHandler : IRequestHandler<RemovePurchasePaymentCommand, PurchaseOrderDto>
{
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IUnitOfWork _uow;

    public RemovePurchasePaymentCommandHandler(IGenericRepository<PurchaseOrder> orders, IUnitOfWork uow)
    {
        _orders = orders; _uow = uow;
    }

    public async Task<PurchaseOrderDto> Handle(RemovePurchasePaymentCommand command, CancellationToken ct)
    {
        var order = await _orders.QueryTracked().Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == command.OrderId, ct)
            ?? throw new NotFoundException(ErrorCodes.Purchase.NotFound, "Purchase order not found.");

        order.RemovePayment(command.PaymentId, command.UserId, DateTime.UtcNow);
        await _uow.SaveChangesAsync(ct);

        return (await _orders.Query().FindDtoAsync(order.Id, ct))!;
    }
}
