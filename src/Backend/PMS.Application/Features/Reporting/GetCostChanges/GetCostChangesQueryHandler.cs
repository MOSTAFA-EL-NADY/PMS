using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Expenses.Common;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetCostChanges;

public class GetCostChangesQueryHandler : IRequestHandler<GetCostChangesQuery, PagedResult<CostChangeDto>>
{
    private readonly IGenericRepository<GoodsReceiptLine> _lines;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<Supplier> _suppliers;
    private readonly IPaginator _paginator;

    public GetCostChangesQueryHandler(
        IGenericRepository<GoodsReceiptLine> lines, IGenericRepository<ProductVariant> variants,
        IGenericRepository<Supplier> suppliers, IPaginator paginator)
    {
        _lines = lines; _variants = variants; _suppliers = suppliers; _paginator = paginator;
    }

    public async Task<PagedResult<CostChangeDto>> Handle(GetCostChangesQuery q, CancellationToken ct)
    {
        var from = ReportMath.AsUtc(q.From);
        var to = ReportMath.AsUtc(q.To);
        var all = _lines.Query();

        // Each delivery in the period next to the item's previous delivered cost (a scalar subquery per
        // line), read once. Filtered, sorted and paged in the database, EF repeated that subquery in
        // the filter and in the sort, six times per line, and once more to count (regression B10).
        var deliveries = await _lines.Query().ReceivedIn(from, to, ExpenseRules.StoreOrNull(q.StoreId))
            .Select(l => new
            {
                l.Id,
                l.VariantId,
                l.UnitCost,
                ReceivedAt = l.GoodsReceipt!.ReceivedAt,
                SupplierId = l.GoodsReceipt.PurchaseOrder!.SupplierId,
                Previous = all
                    .Where(p => p.VariantId == l.VariantId && p.GoodsReceipt!.ReceivedAt < l.GoodsReceipt!.ReceivedAt)
                    .OrderByDescending(p => p.GoodsReceipt!.ReceivedAt)
                    .Select(p => (decimal?)p.UnitCost)
                    .FirstOrDefault()
            })
            .ToListAsync(ct);

        var changed = deliveries
            .Where(x => x.Previous is { } previous && previous != x.UnitCost)
            .OrderByDescending(x => Math.Abs(x.UnitCost - x.Previous!.Value) / (x.Previous == 0 ? 1 : x.Previous!.Value))
            .ThenByDescending(x => x.ReceivedAt).ThenBy(x => x.Id)
            .ToList();
        return await _paginator.PaginateAsync(changed, q, async (items, token) =>
        {
            var info = await _variants.LoadAsync(items.Select(x => x.VariantId), token);
            var supplierIds = items.Select(x => x.SupplierId).Distinct().ToList();
            var names = await _suppliers.Query().Where(s => supplierIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name, token);
            return items.Select(x => new CostChangeDto
            {
                VariantId = x.VariantId,
                ProductName = info.GetValueOrDefault(x.VariantId)?.ProductName ?? string.Empty,
                Sku = info.GetValueOrDefault(x.VariantId)?.Sku ?? string.Empty,
                Supplier = names.GetValueOrDefault(x.SupplierId, string.Empty),
                ReceivedAt = x.ReceivedAt,
                PreviousCost = x.Previous!.Value,
                NewCost = x.UnitCost,
                ChangePercent = x.Previous == 0 ? null
                    : Math.Round((x.UnitCost - x.Previous.Value) / x.Previous.Value * 100m, ReportMath.PercentScale, MidpointRounding.AwayFromZero)
            }).ToList();
        }, ct);
    }
}
