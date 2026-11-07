using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Purchasing.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.UpdateSupplier;

public class UpdateSupplierCommandHandler : IRequestHandler<UpdateSupplierCommand, SupplierDto>
{
    private readonly IGenericRepository<Supplier> _suppliers;
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IUnitOfWork _uow;

    public UpdateSupplierCommandHandler(IGenericRepository<Supplier> suppliers, IGenericRepository<PurchaseOrder> orders, IUnitOfWork uow)
    {
        _suppliers = suppliers; _orders = orders; _uow = uow;
    }

    public async Task<SupplierDto> Handle(UpdateSupplierCommand command, CancellationToken ct)
    {
        var supplier = await _suppliers.QueryTracked().FirstOrDefaultAsync(s => s.Id == command.Id, ct)
            ?? throw new NotFoundException(ErrorCodes.Supplier.NotFound, "Supplier not found.");
        await _suppliers.EnsureNameFreeAsync(command.Request.Name.Trim(), supplier.Id, ct);

        supplier.Apply(command.Request);
        await _uow.SaveChangesAsync(ct);

        return await _suppliers.Query().Where(s => s.Id == supplier.Id).ToDtos(_orders.Query()).FirstAsync(ct);
    }
}
