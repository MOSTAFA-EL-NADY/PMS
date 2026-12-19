using MediatR;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Entities;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.ScanPosItem;

public class ScanPosItemQueryHandler : IRequestHandler<ScanPosItemQuery, PosItemDto>
{
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<Store> _stores;
    private readonly ICurrentUserPermissions _permissions;

    public ScanPosItemQueryHandler(
        IGenericRepository<ProductVariant> variants, IGenericRepository<Store> stores, ICurrentUserPermissions permissions)
    {
        _variants = variants;
        _stores = stores;
        _permissions = permissions;
    }

    public async Task<PosItemDto> Handle(ScanPosItemQuery request, CancellationToken ct)
    {
        await PosStores.EnsureSellingStoreAsync(_stores, request.StoreId, ct);

        var code = request.Code.Trim();
        var skuKey = code.ToLower();

        // Barcode matches exactly (scanners emit it verbatim); SKU case-insensitively, since
        // cashiers type it. A barcode match wins if a code happens to be both.
        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        var items = await _variants.Query().Sellable()
            .Where(v => v.Barcode == code || v.Sku.ToLower() == skuKey)
            .OrderByDescending(v => v.Barcode == code)
            .Take(1)
            .ToPosItemsAsync(request.StoreId, costVisible, ct);

        return items.FirstOrDefault()
            ?? throw new NotFoundException(ErrorCodes.Pos.ItemNotFound,
                $"No sellable item matches '{code}'.", ("code", code));
    }
}
