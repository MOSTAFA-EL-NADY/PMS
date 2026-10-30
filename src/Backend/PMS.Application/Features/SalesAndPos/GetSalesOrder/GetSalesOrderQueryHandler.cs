using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.GetSalesOrder;

public class GetSalesOrderQueryHandler : IRequestHandler<GetSalesOrderQuery, SalesOrderDto?>
{
    private readonly IGenericRepository<SalesOrder> _orders;

    public GetSalesOrderQueryHandler(IGenericRepository<SalesOrder> orders) => _orders = orders;

    public Task<SalesOrderDto?> Handle(GetSalesOrderQuery request, CancellationToken ct)
        => _orders.Query().FindDtoAsync(request.Id, ct);
}
