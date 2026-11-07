using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Purchasing.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.GetPurchaseOrderTotals;

public class GetPurchaseOrderTotalsQueryHandler : IRequestHandler<GetPurchaseOrderTotalsQuery, PurchaseOrderTotalsDto>
{
    private readonly IGenericRepository<PurchaseOrder> _orders;

    public GetPurchaseOrderTotalsQueryHandler(IGenericRepository<PurchaseOrder> orders) => _orders = orders;

    public async Task<PurchaseOrderTotalsDto> Handle(GetPurchaseOrderTotalsQuery request, CancellationToken ct)
    {
        var counts = await _orders.Query()
            .Apply(request.SupplierId, request.StoreId, request.Search)
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        int Of(PurchaseOrderStatus s) => counts.GetValueOrDefault(s);
        return new PurchaseOrderTotalsDto
        {
            Draft = Of(PurchaseOrderStatus.Draft),
            Ordered = Of(PurchaseOrderStatus.Ordered),
            PartiallyReceived = Of(PurchaseOrderStatus.PartiallyReceived),
            Received = Of(PurchaseOrderStatus.Received),
            Closed = Of(PurchaseOrderStatus.Closed),
            Cancelled = Of(PurchaseOrderStatus.Cancelled)
        };
    }
}
