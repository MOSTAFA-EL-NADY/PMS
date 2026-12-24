using System.Linq.Expressions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.InventoryControl.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.GetInventory;

/// <summary>
/// The stock list: every stock row plus, for each active item never stocked at an active store,
/// a row at zero (see <see cref="StockPositions"/>), so "out of stock" lists everything that is.
/// </summary>
public class GetInventoryQueryHandler : IRequestHandler<GetInventoryQuery, PagedResult<InventoryItemDto>>
{
    internal static readonly SortKeys<StockPosition> Sorts = new SortKeys<StockPosition>()
        .Add("name", p => p.ProductName)
        .Add("sku", p => p.Sku)
        .Add("store", p => p.Store)
        .Add("onHand", p => p.OnHand)
        .Add("reorderPoint", p => p.ReorderPoint)
        .Add("lastUpdated", p => p.LastUpdated, missing: p => p.LastUpdated == null);

    private readonly IGenericRepository<InventoryStock> _stock;
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<Store> _stores;
    private readonly IPaginator _paginator;

    public GetInventoryQueryHandler(
        IGenericRepository<InventoryStock> stock, IGenericRepository<ProductVariant> variants,
        IGenericRepository<Store> stores, IPaginator paginator)
    {
        _stock = stock;
        _variants = variants;
        _stores = stores;
        _paginator = paginator;
    }

    public async Task<PagedResult<InventoryItemDto>> Handle(GetInventoryQuery request, CancellationToken ct)
    {
        // The tenant filter hides other tenants' stores, so a foreign id reads as unknown (404).
        if (request.StoreId is { } storeId && !await _stores.Query().AnyAsync(s => s.Id == storeId, ct))
            throw new NotFoundException(ErrorCodes.Store.NotFound, "Store not found.");

        // Search and category narrow the items; the positions and their count share the same rule.
        Expression<Func<ProductVariant, bool>>? matches = null;
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            matches = v => v.Product!.Name.ToLower().Contains(term) || v.Sku.ToLower().Contains(term);
        }
        if (ListFilters.IsSet(request.Category))
        {
            var category = request.Category!;
            matches = matches is null
                ? v => v.Product!.Category!.Name == category
                : And(matches, v => v.Product!.Category!.Name == category);
        }
        var status = ListFilters.IsSet(request.Status) ? request.Status : null;

        var items = matches is null ? _variants.Query() : _variants.Query().Where(matches);
        var query = StockPositions.Query(_stock.Query(), items, _stores.Query(), request.StoreId);
        if (status is not null)
            query = query.WhereStatus(status);

        var chosen = Sorts.Order(query, request.Sort);
        var ordered = (chosen is null ? query.OrderBy(p => p.ProductName) : chosen.ThenBy(p => p.ProductName))
            .ThenBy(p => p.Sku).ThenBy(p => p.Store).ThenBy(p => p.StoreId);
        var opposite = Sorts.Order(query, request.Sort, reversed: true);
        var reversed = (opposite is null
                ? query.OrderByDescending(p => p.ProductName) : opposite.ThenByDescending(p => p.ProductName))
            .ThenByDescending(p => p.Sku)
            .ThenByDescending(p => p.Store).ThenByDescending(p => p.StoreId);

        // Counted from the stock rows and the active items, not by building every item × store pair (B04).
        return await _paginator.PaginateAsync(ordered, reversed, request,
            token => StockPositionStats.CountAsync(_stock.Query(), _variants.Query(), _stores.Query(),
                request.StoreId, matches, status, token),
            async (page, token) =>
        {
            var positions = await page.ToListAsync(token);
            // Attribute badges for the page's items, in one query (a set operation can't carry them).
            var ids = positions.Select(p => p.VariantId).Distinct().ToList();
            var attrs = (await _variants.Query()
                    .Where(v => ids.Contains(v.Id))
                    .SelectMany(v => v.AttributeMap
                        // Ordered by attribute Label, matching GetCategoriesQueryHandler.
                        .OrderBy(m => m.Value!.Attribute!.Label)
                        .Select(m => new { VariantId = v.Id, m.Value!.Attribute!.Key, m.Value!.ValueName }))
                    .ToListAsync(token))
                .GroupBy(a => a.VariantId)
                .ToDictionary(g => g.Key, g => g.GroupBy(a => a.Key).ToDictionary(k => k.Key, k => k.First().ValueName));

            return positions.Select(p => new InventoryItemDto
            {
                Id = p.StockId ?? Guid.Empty,
                Stocked = p.StockId is not null,
                VariantId = p.VariantId,
                ProductName = p.ProductName,
                Sku = p.Sku,
                Category = p.Category,
                OnHand = p.OnHand,
                Reserved = p.Reserved,
                Available = p.OnHand - p.Reserved,
                ReorderPoint = p.ReorderPoint,
                StoreId = p.StoreId,
                Store = p.Store,
                LastUpdated = p.LastUpdated,
                Status = StockStatusCodes.For(p.OnHand, p.ReorderPoint),
                AttributeValues = attrs.GetValueOrDefault(p.VariantId) ?? new Dictionary<string, string>()
            }).ToList();
        }, ct);
    }

    /// <summary>Both conditions, on one parameter (EF translates the combined body as one WHERE).</summary>
    private static Expression<Func<ProductVariant, bool>> And(
        Expression<Func<ProductVariant, bool>> left, Expression<Func<ProductVariant, bool>> right)
    {
        var body = new ParameterSwap(right.Parameters[0], left.Parameters[0]).Visit(right.Body);
        return Expression.Lambda<Func<ProductVariant, bool>>(Expression.AndAlso(left.Body, body), left.Parameters);
    }

    private sealed class ParameterSwap(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
    }
}
