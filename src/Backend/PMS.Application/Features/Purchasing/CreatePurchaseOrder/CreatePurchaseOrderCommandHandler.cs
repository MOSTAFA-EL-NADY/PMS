using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Purchasing.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.CreatePurchaseOrder;

/// <summary>Creates a draft and gives it the tenant's next PO number, in one transaction.</summary>
public class CreatePurchaseOrderCommandHandler : IRequestHandler<CreatePurchaseOrderCommand, PurchaseOrderDto>
{
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IGenericRepository<Supplier> _suppliers;
    private readonly IGenericRepository<Store> _stores;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IReceiptNumberAllocator _numbers;
    private readonly IUnitOfWork _uow;

    public CreatePurchaseOrderCommandHandler(
        IGenericRepository<PurchaseOrder> orders, IGenericRepository<Supplier> suppliers, IGenericRepository<Store> stores,
        IGenericRepository<ProductVariant> variants, IReceiptNumberAllocator numbers, IUnitOfWork uow)
    {
        _orders = orders; _suppliers = suppliers; _stores = stores; _variants = variants; _numbers = numbers; _uow = uow;
    }

    public async Task<PurchaseOrderDto> Handle(CreatePurchaseOrderCommand command, CancellationToken ct)
    {
        var r = command.Request;
        await _suppliers.EnsureActiveSupplierAsync(r.SupplierId, ct);
        await _stores.EnsureActiveStoreAsync(r.StoreId, ct);
        var lines = await _variants.ResolveLinesAsync(r.Lines, ct);

        var orderId = await _uow.ExecuteInTransactionAsync(async tx =>
        {
            var order = new PurchaseOrder { CreatedByUserId = command.UserId };
            order.SetDetails(r.SupplierId, r.StoreId, r.ExpectedDate, r.Notes);
            order.SetLines(lines);
            await _orders.AddAsync(order, tx);
            order.PoNumber = await _numbers.NextPurchaseOrderAsync(tx);
            await _uow.SaveChangesAsync(tx);
            return order.Id;
        }, ct);

        return (await _orders.Query().FindDtoAsync(orderId, ct))!;
    }
}
