using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetSlowMovers;

public class GetSlowMoversQueryHandler : IRequestHandler<GetSlowMoversQuery, PagedResult<SlowMoverDto>>
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<SalesOrderLine> _saleLines;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IPaginator _paginator;
    private readonly ICurrentUserPermissions _permissions;

    public GetSlowMoversQueryHandler(
        IGenericRepository<InventoryStock> stock, IGenericRepository<SalesOrderLine> saleLines,
        IGenericRepository<ProductVariant> variants, IPaginator paginator, ICurrentUserPermissions permissions)
    {
        _stock = stock; _saleLines = saleLines; _variants = variants; _paginator = paginator;
        _permissions = permissions;
    }

    public async Task<PagedResult<SlowMoverDto>> Handle(GetSlowMoversQuery request, CancellationToken ct)
    {
        // The value tied up in each item is at cost, so it goes out only with catalog.cost.view.
        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        var since = DateTime.UtcNow.AddDays(-request.Days);
        var storeId = request.StoreId is { } id && id != Guid.Empty ? id : (Guid?)null;

        var sold = _saleLines.Query().Where(l => l.Order!.Status != OrderStatus.Voided);
        if (storeId is { } store)
            sold = sold.Where(l => l.Order!.StoreId == store);
        var soldRecently = sold.Where(l => l.Order!.TransactionDateTime >= since).Select(l => l.VariantId);

        var rows = _stock.Query().InStock(storeId)
            .Where(s => !soldRecently.Contains(s.VariantId))
            .GroupBy(s => s.VariantId)
            .Select(g => new { VariantId = g.Key, OnHand = g.Sum(s => s.OnHand), CostValue = g.Sum(s => s.CostValue) })
            .OrderByDescending(x => x.CostValue).ThenBy(x => x.VariantId);

        return await _paginator.PaginateAsync(rows, request, async (page, token) =>
        {
            var items = await page.ToListAsync(token);
            var ids = items.Select(x => x.VariantId).ToList();
            var info = await _variants.LoadAsync(ids, token);
            var lastSold = await sold.Where(l => ids.Contains(l.VariantId))
                .GroupBy(l => l.VariantId)
                .Select(g => new { VariantId = g.Key, At = g.Max(l => l.Order!.TransactionDateTime) })
                .ToDictionaryAsync(x => x.VariantId, x => x.At, token);
            return items.Select(x =>
            {
                var variant = info.GetValueOrDefault(x.VariantId);
                return new SlowMoverDto
                {
                    VariantId = x.VariantId,
                    ProductName = variant?.ProductName ?? string.Empty,
                    Sku = variant?.Sku ?? string.Empty,
                    OnHand = x.OnHand,
                    CostValue = costVisible ? ReportMath.Money(x.CostValue) : null,
                    LastSoldAt = lastSold.TryGetValue(x.VariantId, out var at) ? at : null
                };
            }).ToList();
        }, ct);
    }
}
