using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.GetPosItemsSnapshot;

public class GetPosItemsSnapshotQueryHandler : IRequestHandler<GetPosItemsSnapshotQuery, PosItemsSnapshotPageDto>
{
    private readonly IGenericRepository<ProductVariant> _variants;
    private readonly IGenericRepository<Store> _stores;
    private readonly ICurrentUserPermissions _permissions;

    public GetPosItemsSnapshotQueryHandler(
        IGenericRepository<ProductVariant> variants, IGenericRepository<Store> stores, ICurrentUserPermissions permissions)
    {
        _variants = variants;
        _stores = stores;
        _permissions = permissions;
    }

    public async Task<PosItemsSnapshotPageDto> Handle(GetPosItemsSnapshotQuery request, CancellationToken ct)
    {
        // Read before the rows, so whatever changes while they're read is "after" it next time.
        var asOf = DateTime.UtcNow;
        await PosStores.EnsureTillStoreAsync(_stores, request.StoreId, ct);
        var costVisible = await _permissions.HasAsync(Permissions.Catalog.CostView, ct);
        var after = CursorKey.Of(request.Cursor)?.Id;

        if (request.ChangedSince is not { } changedSince)
        {
            var sellable = _variants.Query().Sellable();
            if (after is { } last)
                sellable = sellable.Where(v => v.Id.CompareTo(last) > 0);
            var page = await CursorPaging.TakeAsync(sellable.OrderBy(v => v.Id), request,
                (rows, token) => rows.ToPosItemsAsync(request.StoreId, costVisible, token),
                item => new CursorKey(item.VariantId), ct);
            return new PosItemsSnapshotPageDto { Items = page.Items, Next = page.Next, AsOf = asOf };
        }

        var since = ReportMath.AsUtc(changedSince).AddMinutes(-SaleLimits.SnapshotOverlapMinutes);
        var storeId = request.StoreId;
        var changed = _variants.Query().Where(v =>
            v.CreatedAt > since || v.UpdatedAt > since
            || v.Product!.UpdatedAt > since
            || v.Product.Category!.UpdatedAt > since
            || v.Product.Media.Any(m => m.CreatedAt > since || m.UpdatedAt > since)
            || v.AttributeMap.Any(m => m.Value!.UpdatedAt > since || m.Value.Attribute!.UpdatedAt > since)
            || v.Stocks.Any(s => s.StoreId == storeId && (s.CreatedAt > since || s.UpdatedAt > since)));
        if (after is { } lastChanged)
            changed = changed.Where(v => v.Id.CompareTo(lastChanged) > 0);

        var ids = await CursorPaging.TakeAsync(changed.OrderBy(v => v.Id).Select(v => v.Id), request,
            (rows, token) => rows.ToListAsync(token), id => new CursorKey(id), ct);
        var idList = ids.Items.ToList();
        var items = idList.Count == 0
            ? new List<PosItemDto>()
            : await _variants.Query().Sellable().Where(v => idList.Contains(v.Id)).OrderBy(v => v.Id)
                .ToPosItemsAsync(request.StoreId, costVisible, ct);
        var selling = items.Select(i => i.VariantId).ToHashSet();
        return new PosItemsSnapshotPageDto
        {
            Items = items,
            RemovedIds = idList.Where(id => !selling.Contains(id)).ToList(),
            Next = ids.Next,
            AsOf = asOf
        };
    }
}
