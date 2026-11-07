using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Purchasing.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.ClosePurchaseOrder;

public class ClosePurchaseOrderCommandHandler : IRequestHandler<ClosePurchaseOrderCommand, PurchaseOrderDto>
{
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IUnitOfWork _uow;

    public ClosePurchaseOrderCommandHandler(IGenericRepository<PurchaseOrder> orders, IUnitOfWork uow)
    {
        _orders = orders; _uow = uow;
    }

    public async Task<PurchaseOrderDto> Handle(ClosePurchaseOrderCommand command, CancellationToken ct)
    {
        var order = await _orders.QueryTracked().FirstOrDefaultAsync(o => o.Id == command.Id, ct)
            ?? throw new NotFoundException(ErrorCodes.Purchase.NotFound, "Purchase order not found.");
        order.Close(command.Reason, DateTime.UtcNow);
        await _uow.SaveChangesAsync(ct);
        return (await _orders.Query().FindDtoAsync(order.Id, ct))!;
    }
}
