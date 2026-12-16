using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Loyalty;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.GetSalesOrder;

public class GetSalesOrderQueryHandler : IRequestHandler<GetSalesOrderQuery, SalesOrderDto?>
{
    private readonly IGenericRepository<SalesOrder> _orders;
    private readonly SaleLoyalty _loyalty;

    public GetSalesOrderQueryHandler(IGenericRepository<SalesOrder> orders, SaleLoyalty loyalty)
    {
        _orders = orders; _loyalty = loyalty;
    }

    public async Task<SalesOrderDto?> Handle(GetSalesOrderQuery request, CancellationToken ct)
        => await _orders.Query().FindDtoAsync(request.Id, await _loyalty.IsEnabledAsync(ct), ct);
}
