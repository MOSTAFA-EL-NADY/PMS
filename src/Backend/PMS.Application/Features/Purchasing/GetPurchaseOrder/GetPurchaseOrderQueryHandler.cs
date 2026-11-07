using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Purchasing.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.GetPurchaseOrder;

public class GetPurchaseOrderQueryHandler : IRequestHandler<GetPurchaseOrderQuery, PurchaseOrderDto?>
{
    private readonly IGenericRepository<PurchaseOrder> _orders;

    public GetPurchaseOrderQueryHandler(IGenericRepository<PurchaseOrder> orders) => _orders = orders;

    public Task<PurchaseOrderDto?> Handle(GetPurchaseOrderQuery request, CancellationToken ct)
        => _orders.Query().FindDtoAsync(request.Id, ct);
}
