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
        // Every line joined to its item's category, then added up per category: one pass, hashed
        // (0.9 s for a year of a 750,000-sale shop). Adding up per item first and looking each
        // item's category up after took 2.2 s, and a join after that per-item total let PostgreSQL
        // recompute the total once per catalog row (regression B10).
        var rows = (
                from f in SalesFacts.LineFacts(_saleLines, _returnLines,
                    ReportMath.AsUtc(request.From), ReportMath.AsUtc(request.To), request.StoreId)
                join v in _variants.Query() on f.VariantId equals v.Id
                join p in _products.Query() on v.ProductId equals p.Id
                select new { p.CategoryId, f.Quantity, f.NetSales, f.Cost })
            .GroupBy(x => x.CategoryId)
            .Select(g => new
            {
                CategoryId = g.Key,
                Quantity = g.Sum(x => x.Quantity),
                NetSales = g.Sum(x => x.NetSales),
                Cost = g.Sum(x => x.Cost)
            })
            .OrderByDescending(x => x.NetSales).ThenBy(x => x.CategoryId);

        // One row per category, so the whole answer is small: read it once and page it here. Paging
        // it in the database added the year's lines up twice, once to count (regression B10).
        var all = await rows.ToListAsync(ct);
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
