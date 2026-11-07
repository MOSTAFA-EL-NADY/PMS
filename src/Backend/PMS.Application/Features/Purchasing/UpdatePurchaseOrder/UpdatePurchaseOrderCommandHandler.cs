using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Purchasing.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.UpdatePurchaseOrder;

public class UpdatePurchaseOrderCommandHandler : IRequestHandler<UpdatePurchaseOrderCommand, PurchaseOrderDto>
{
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IGenericRepository<PurchaseOrderLine> _lines;
    private readonly IGenericRepository<Supplier> _suppliers;
    private readonly IGenericRepository<Store> _stores;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IUnitOfWork _uow;

    public UpdatePurchaseOrderCommandHandler(
        IGenericRepository<PurchaseOrder> orders, IGenericRepository<PurchaseOrderLine> lines, IGenericRepository<Supplier> suppliers,
        IGenericRepository<Store> stores, IGenericRepository<ProductVariant> variants, IUnitOfWork uow)
    {
        _orders = orders; _lines = lines; _suppliers = suppliers; _stores = stores; _variants = variants; _uow = uow;
    }

    public async Task<PurchaseOrderDto> Handle(UpdatePurchaseOrderCommand command, CancellationToken ct)
    {
        var r = command.Request;
        var order = await _orders.QueryTracked().Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == command.Id, ct)
            ?? throw new NotFoundException(ErrorCodes.Purchase.NotFound, "Purchase order not found.");
        // Checked before the lookups, so an ordered PO says why it can't change.
        if (!order.IsEditable)
            throw new BusinessRuleException(ErrorCodes.Purchase.NotEditable,
                "Only a draft purchase order can be changed.", ("status", PurchaseStatusCodes.ToCode(order.Status)));

        await _suppliers.EnsureActiveSupplierAsync(r.SupplierId, ct);
        await _stores.EnsureActiveStoreAsync(r.StoreId, ct);
        var items = await _variants.ResolveLinesAsync(r.Lines, ct);

        var existing = order.Lines.Select(l => l.Id).ToHashSet();
        order.SetDetails(r.SupplierId, r.StoreId, r.ExpectedDate, r.Notes);
        order.SetLines(items);
        // Added explicitly: their ids are already set, so EF would otherwise take them for existing rows.
        foreach (var line in order.Lines.Where(l => !existing.Contains(l.Id)))
            await _lines.AddAsync(line, ct);

        await _uow.SaveChangesAsync(ct);
        return (await _orders.Query().FindDtoAsync(order.Id, ct))!;
    }
}
