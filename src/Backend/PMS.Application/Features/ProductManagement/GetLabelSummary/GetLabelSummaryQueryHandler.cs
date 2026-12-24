using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Features.ProductManagement.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.GetLabelSummary;

public class GetLabelSummaryQueryHandler : IRequestHandler<GetLabelSummaryQuery, LabelSummaryDto>
{
    private readonly ProductListing _listing;
    private readonly ICurrentUserPermissions _permissions;

    public GetLabelSummaryQueryHandler(
        IGenericRepository<ProductVariant> variants, IGenericRepository<InventoryStock> stock,
        IGenericRepository<Store> stores, ICurrentUserPermissions permissions)
    {
        _listing = new ProductListing(variants, stock, stores);
        _permissions = permissions;
    }

    public async Task<LabelSummaryDto> Handle(GetLabelSummaryQuery request, CancellationToken ct)
    {
        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        var filter = new ProductListFilter(
            request.Search, request.Category, request.Status, request.StoreId, request.PriceCheck, request.PriceChangedSince);
        var matching = await _listing.FilterAsync(filter, costVisible, ct);
        var inStock = await _listing.FilterAsync(filter with { InStockOnly = true }, costVisible, ct);

        return new LabelSummaryDto
        {
            ItemCount = await matching.CountAsync(ct),
            InStockItemCount = await inStock.CountAsync(ct)
        };
    }
}
