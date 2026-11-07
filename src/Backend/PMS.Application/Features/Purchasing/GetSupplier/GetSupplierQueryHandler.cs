using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Purchasing.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.GetSupplier;

public class GetSupplierQueryHandler : IRequestHandler<GetSupplierQuery, SupplierDto?>
{
    private readonly IGenericRepository<Supplier> _suppliers;
    private readonly IGenericRepository<PurchaseOrder> _orders;

    public GetSupplierQueryHandler(IGenericRepository<Supplier> suppliers, IGenericRepository<PurchaseOrder> orders)
    {
        _suppliers = suppliers; _orders = orders;
    }

    public Task<SupplierDto?> Handle(GetSupplierQuery request, CancellationToken ct)
        => _suppliers.Query().Where(s => s.Id == request.Id).ToDtos(_orders.Query()).FirstOrDefaultAsync(ct);
}
