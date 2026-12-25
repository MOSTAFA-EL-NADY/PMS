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
        // Only sales are added up in the database, per item; which category an item belongs to is read
        // separately and joined here. Joining the sale lines to the catalog in SQL is a little faster
        // on a big shop, but on a shop PostgreSQL has no statistics for yet (just opened, or just
        // loaded with sales) it picks a nested loop over the catalog and the report never answers
        // (see LineFact; checked by QueryShapeTests).
        var items = await SalesFacts.LineFacts(_saleLines, _returnLines,
                ReportMath.AsUtc(request.From), ReportMath.AsUtc(request.To), request.StoreId)
            .GroupBy(f => f.VariantId)
            .Select(g => new
            {
                VariantId = g.Key,
                Quantity = g.Sum(x => x.Quantity),
                NetSales = g.Sum(x => x.NetSales),
                Cost = g.Sum(x => x.Cost)
            })
            .ToListAsync(ct);

        var variantIds = items.Select(x => x.VariantId).ToList();
        var productOf = await _variants.Query().Where(v => variantIds.Contains(v.Id))
            .Select(v => new { v.Id, v.ProductId })
            .ToDictionaryAsync(v => v.Id, v => v.ProductId, ct);
        var productIds = productOf.Values.Distinct().ToList();
        var categoryOf = await _products.Query().Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.CategoryId })
            .ToDictionaryAsync(p => p.Id, p => p.CategoryId, ct);

        // One row per category, so the whole answer is small: it is paged here.
        var all = items
            .GroupBy(x => categoryOf[productOf[x.VariantId]])
            .Select(g => new
            {
                CategoryId = g.Key,
                Quantity = g.Sum(x => x.Quantity),
                NetSales = g.Sum(x => x.NetSales),
                Cost = g.Sum(x => x.Cost)
            })
            .OrderByDescending(x => x.NetSales).ThenBy(x => x.CategoryId)
            .ToList();
        var ids = all.Select(x => x.CategoryId).ToList();
        var names = await _categories.Query().Where(c => ids.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, ct);
        return _paginator.Paginate(all.Select(x =>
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
        }).ToList(), request);
    }
}
