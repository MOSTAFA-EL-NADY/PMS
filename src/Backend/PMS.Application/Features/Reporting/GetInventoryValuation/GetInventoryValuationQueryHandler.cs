using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetInventoryValuation;

public class GetInventoryValuationQueryHandler
    : IRequestHandler<GetInventoryValuationQuery, PagedResult<InventoryValuationRowDto>>
{
    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IPaginator _paginator;

    public GetInventoryValuationQueryHandler(
        IGenericRepository<InventoryStock> stock, IGenericRepository<ProductVariant> variants, IPaginator paginator)
    {
        _stock = stock; _variants = variants; _paginator = paginator;
    }

    public Task<PagedResult<InventoryValuationRowDto>> Handle(GetInventoryValuationQuery request, CancellationToken ct)
    {
        var rows = _stock.Query().InStock(request.StoreId)
            .GroupBy(s => s.VariantId)
            .Select(g => new
            {
                VariantId = g.Key,
                OnHand = g.Sum(s => s.OnHand),
                CostValue = g.Sum(s => s.CostValue),
                RetailValue = g.Sum(s => s.RetailValue)
            })
            .OrderByDescending(x => x.CostValue).ThenBy(x => x.VariantId);

        return _paginator.PaginateAsync(rows, request, async (page, token) =>
        {
            var items = await page.ToListAsync(token);
            var info = await _variants.LoadAsync(items.Select(x => x.VariantId), token);
            return items.Select(x =>
            {
                var variant = info.GetValueOrDefault(x.VariantId);
                return new InventoryValuationRowDto
                {
                    VariantId = x.VariantId,
                    ProductName = variant?.ProductName ?? string.Empty,
                    Sku = variant?.Sku ?? string.Empty,
                    OnHand = x.OnHand,
                    UnitCost = variant?.CostPrice ?? 0,
                    SellingPrice = variant?.SellingPrice ?? 0,
                    CostValue = ReportMath.Money(x.CostValue),
                    RetailValue = ReportMath.Money(x.RetailValue)
                };
            }).ToList();
        }, ct);
    }
}
