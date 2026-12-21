using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetProductPerformance;

public class GetProductPerformanceQueryHandler
    : IRequestHandler<GetProductPerformanceQuery, PagedResult<ProductPerformanceDto>>
{
    private readonly IGenericRepository<SalesOrderLine> _saleLines;
    private readonly IGenericRepository<SalesReturnLine> _returnLines;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IPaginator _paginator;
    private readonly ICurrentUserPermissions _permissions;

    public GetProductPerformanceQueryHandler(
        IGenericRepository<SalesOrderLine> saleLines, IGenericRepository<SalesReturnLine> returnLines,
        IGenericRepository<ProductVariant> variants, IPaginator paginator, ICurrentUserPermissions permissions)
    {
        _saleLines = saleLines; _returnLines = returnLines; _variants = variants; _paginator = paginator;
        _permissions = permissions;
    }

    private sealed class Row
    {
        public Guid VariantId { get; init; }
        public int Quantity { get; init; }
        public decimal NetSales { get; init; }
        public decimal Cost { get; init; }
        public int Estimated { get; init; }
    }

    public async Task<PagedResult<ProductPerformanceDto>> Handle(GetProductPerformanceQuery request, CancellationToken ct)
    {
        // Cost, profit and margin go out only with catalog.cost.view; sorting by them would rank by cost.
        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        var sort = request.Sort?.Trim();
        if (!costVisible && sort is ProductSortCodes.Profit or ProductSortCodes.Margin)
            throw new ForbiddenException(ErrorCodes.Auth.Forbidden, "Sorting by profit or margin needs catalog.cost.view.",
                ("permission", Permissions.Catalog.CostView));

        var grouped = SalesFacts.LineFacts(_saleLines, _returnLines,
                ReportMath.AsUtc(request.From), ReportMath.AsUtc(request.To), request.StoreId)
            .GroupBy(f => f.VariantId)
            .Select(g => new Row
            {
                VariantId = g.Key,
                Quantity = g.Sum(f => f.Quantity),
                NetSales = g.Sum(f => f.NetSales),
                Cost = g.Sum(f => f.Cost),
                Estimated = g.Max(f => f.CostEstimated ? 1 : 0)
            });

        IOrderedQueryable<Row> ordered = sort switch
        {
            ProductSortCodes.Quantity => grouped.OrderByDescending(x => x.Quantity),
            ProductSortCodes.Profit => grouped.OrderByDescending(x => x.NetSales - x.Cost),
            ProductSortCodes.Margin => grouped.OrderByDescending(x => x.NetSales == 0 ? 0 : (x.NetSales - x.Cost) / x.NetSales),
            _ => grouped.OrderByDescending(x => x.NetSales)
        };
        var rows = ordered.ThenBy(x => x.VariantId);

        return await _paginator.PaginateAsync(rows, request, async (page, token) =>
        {
            var items = await page.ToListAsync(token);
            var info = await _variants.LoadAsync(items.Select(x => x.VariantId), token);
            return items.Select(x =>
            {
                var netSales = ReportMath.Money(x.NetSales);
                var cost = ReportMath.Money(x.Cost);
                var profit = netSales - cost;
                var variant = info.GetValueOrDefault(x.VariantId);
                return new ProductPerformanceDto
                {
                    VariantId = x.VariantId,
                    ProductName = variant?.ProductName ?? string.Empty,
                    Sku = variant?.Sku ?? string.Empty,
                    Quantity = x.Quantity,
                    NetSales = netSales,
                    Cost = costVisible ? cost : null,
                    GrossProfit = costVisible ? profit : null,
                    MarginPercent = costVisible ? ReportMath.MarginPercent(profit, netSales) : null,
                    CostEstimated = costVisible && x.Estimated == 1
                };
            }).ToList();
        }, ct);
    }
}
