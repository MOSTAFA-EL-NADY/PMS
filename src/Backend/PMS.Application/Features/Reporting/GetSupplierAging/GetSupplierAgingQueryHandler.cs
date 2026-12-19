using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Time;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Expenses.Common;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetSupplierAging;

public class GetSupplierAgingQueryHandler : IRequestHandler<GetSupplierAgingQuery, PagedResult<SupplierAgingRowDto>>
{
    private readonly IGenericRepository<Supplier> _suppliers;
    private readonly IGenericRepository<PurchaseOrder> _orders;
    private readonly IGenericRepository<GoodsReceipt> _receipts;
    private readonly IPaginator _paginator;
    private readonly IBusinessTimeZones _zones;

    public GetSupplierAgingQueryHandler(
        IGenericRepository<Supplier> suppliers, IGenericRepository<PurchaseOrder> orders,
        IGenericRepository<GoodsReceipt> receipts, IPaginator paginator, IBusinessTimeZones zones)
    {
        _suppliers = suppliers; _orders = orders; _receipts = receipts; _paginator = paginator; _zones = zones;
    }

    public async Task<PagedResult<SupplierAgingRowDto>> Handle(GetSupplierAgingQuery q, CancellationToken ct)
    {
        var zone = ReportMath.Zone(await _zones.ForStoreAsync(q.StoreId, ct));
        var storeId = ExpenseRules.StoreOrNull(q.StoreId);
        var owed = _orders.Query().Payable(storeId);

        // Suppliers with unpaid orders, ordered by what they are owed (positive balances only, like the buckets).
        var rows = _suppliers.Query()
            .Select(s => new
            {
                s.Id,
                s.Name,
                Unpaid = owed.Where(o => o.SupplierId == s.Id)
                    .Select(o => ((o.Status == PurchaseOrderStatus.Ordered || o.Status == PurchaseOrderStatus.PartiallyReceived)
                        ? o.OrderedTotal : o.ReceivedTotal) - o.PaidTotal)
                    .Where(remaining => remaining > 0)
                    .Sum(remaining => (decimal?)remaining) ?? 0m
            })
            .Where(x => x.Unpaid > 0)
            .OrderByDescending(x => x.Unpaid).ThenBy(x => x.Name).ThenBy(x => x.Id);

        return await _paginator.PaginateAsync(rows, q, async (page, token) =>
        {
            var items = await page.ToListAsync(token);
            var aging = await SupplierAging.LoadAsync(_orders, _receipts, storeId, items.Select(x => x.Id).ToList(), zone, token);
            return items.Select(x => new SupplierAgingRowDto
            {
                SupplierId = x.Id,
                Supplier = x.Name,
                Owed = aging.GetValueOrDefault(x.Id) ?? new OwedAgingDto()
            }).ToList();
        }, ct);
    }
}
