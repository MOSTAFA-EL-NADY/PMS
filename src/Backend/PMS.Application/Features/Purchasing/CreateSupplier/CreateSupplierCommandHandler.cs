using PMS.Application.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Purchasing.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.CreateSupplier;

public class CreateSupplierCommandHandler : IRequestHandler<CreateSupplierCommand, SupplierDto>
{
    private readonly IGenericRepository<Supplier> _suppliers;
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IUnitOfWork _uow;

    public CreateSupplierCommandHandler(IGenericRepository<Supplier> suppliers, IGenericRepository<PurchaseOrder> orders, IUnitOfWork uow)
    {
        _suppliers = suppliers; _orders = orders; _uow = uow;
    }

    public async Task<SupplierDto> Handle(CreateSupplierCommand command, CancellationToken ct)
    {
        await _suppliers.EnsureNameFreeAsync(command.Request.Name.Trim(), null, ct);

        var supplier = new Supplier();
        supplier.Apply(command.Request);
        await _suppliers.AddAsync(supplier, ct);
        // Another save may have taken the name since the check: name it (B13).
        await _uow.SaveCheckingAsync(() => _suppliers.EnsureNameFreeAsync(command.Request.Name.Trim(), null, ct), ct);

        return await _suppliers.Query().Where(s => s.Id == supplier.Id).ToDtos(_orders.Query()).FirstAsync(ct);
    }
}
