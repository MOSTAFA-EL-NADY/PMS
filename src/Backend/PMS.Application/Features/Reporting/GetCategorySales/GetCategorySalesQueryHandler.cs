using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetCategorySales;

public class GetCategorySalesQueryHandler : IRequestHandler<GetCategorySalesQuery, PagedResult<CategorySalesDto>>
{
    private readonly IGenericRepository<SalesOrderLine> _saleLines;
    private readonly IGenericRepository<SalesReturnLine> _returnLines;
    private readonly IGenericRepository<Category> _categories;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<Product> _products;
    private readonly IPaginator _paginator;
    private readonly ICurrentUserPermissions _permissions;

    public GetCategorySalesQueryHandler(
        IGenericRepository<SalesOrderLine> saleLines, IGenericRepository<SalesReturnLine> returnLines,
        IGenericRepository<Category> categories, IGenericRepository<ProductVariant> variants,
        IGenericRepository<Product> products, IPaginator paginator, ICurrentUserPermissions permissions)
    {
        _saleLines = saleLines; _returnLines = returnLines; _categories = categories;
        _variants = variants; _products = products; _paginator = paginator;
        _permissions = permissions;
    }

    public async Task<PagedResult<CategorySalesDto>> Handle(GetCategorySalesQuery request, CancellationToken ct)
    {
        // Profit goes out only with catalog.cost.view.
        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        // Add up per item first (no catalog joins, see LineFact). Each item's category is then a
        // scalar subquery on that small result — one indexed lookup per item sold. A JOIN here let
        // PostgreSQL put the per-item aggregate on the inner side of a nested loop and recompute it
        // for every catalog row (5,184 times for 72 items): seconds instead of milliseconds.
        var variants = _variants.Query();
        var products = _products.Query();
        var rows = SalesFacts.LineFacts(_saleLines, _returnLines,
                ReportMath.AsUtc(request.From), ReportMath.AsUtc(request.To), request.StoreId)
            .GroupBy(f => f.VariantId)
            .Select(g => new
            {
                CategoryId = variants.Where(v => v.Id == g.Key)
                    .Join(products, v => v.ProductId, p => p.Id, (v, p) => p.CategoryId)
                    .FirstOrDefault(),
                Quantity = g.Sum(f => f.Quantity),
                NetSales = g.Sum(f => f.NetSales),
                Cost = g.Sum(f => f.Cost)
            })
            .GroupBy(x => x.CategoryId)
            .Select(g => new
            {
                CategoryId = g.Key,
                Quantity = g.Sum(x => x.Quantity),
                NetSales = g.Sum(x => x.NetSales),
                Cost = g.Sum(x => x.Cost)
            })
            .OrderByDescending(x => x.NetSales).ThenBy(x => x.CategoryId);

        return await _paginator.PaginateAsync(rows, request, async (page, token) =>
        {
            var items = await page.ToListAsync(token);
            var ids = items.Select(x => x.CategoryId).ToList();
            var names = await _categories.Query().Where(c => ids.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Name, token);
            return items.Select(x =>
            {
                var netSales = ReportMath.Money(x.NetSales);
                return new CategorySalesDto
                {
                    CategoryId = x.CategoryId,
                    Category = names.GetValueOrDefault(x.CategoryId, string.Empty),
                    Quantity = x.Quantity,
                    NetSales = netSales,
                    GrossProfit = costVisible ? netSales - ReportMath.Money(x.Cost) : null
                };
            }).ToList();
        }, ct);
    }
}
