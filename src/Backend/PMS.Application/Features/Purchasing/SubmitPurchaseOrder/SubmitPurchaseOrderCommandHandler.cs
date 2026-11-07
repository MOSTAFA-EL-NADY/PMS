using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Purchasing.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.SubmitPurchaseOrder;

public class SubmitPurchaseOrderCommandHandler : IRequestHandler<SubmitPurchaseOrderCommand, PurchaseOrderDto>
{
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IGenericRepository<Supplier> _suppliers;
    private readonly IGenericRepository<Store> _stores;
    private readonly IUnitOfWork _uow;

    public SubmitPurchaseOrderCommandHandler(
        IGenericRepository<PurchaseOrder> orders, IGenericRepository<Supplier> suppliers, IGenericRepository<Store> stores, IUnitOfWork uow)
    {
        _orders = orders; _suppliers = suppliers; _stores = stores; _uow = uow;
    }

    public async Task<PurchaseOrderDto> Handle(SubmitPurchaseOrderCommand command, CancellationToken ct)
    {
        var order = await _orders.QueryTracked().Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == command.Id, ct)
            ?? throw new NotFoundException(ErrorCodes.Purchase.NotFound, "Purchase order not found.");

        // Supplier or store may have been deactivated while the order sat in draft.
        if (order.Status == PurchaseOrderStatus.Draft)
        {
            await _suppliers.EnsureActiveSupplierAsync(order.SupplierId, ct);
            await _stores.EnsureActiveStoreAsync(order.StoreId, ct);
        }
        order.Submit(DateTime.UtcNow);

        await _uow.SaveChangesAsync(ct);
        return (await _orders.Query().FindDtoAsync(order.Id, ct))!;
    }
}
