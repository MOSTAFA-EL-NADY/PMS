using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.GetPosItemsSnapshot;

/// <summary>
/// The till's offline copy of the catalog at one store, in bulk pages ordered by variant id.
/// Without <c>ChangedSince</c>: every sellable item, sold-out ones too (offline, a scan of a sold-out
/// code must still find it). With it: only the items whose variant, product, category, attribute
/// values, primary picture or stock at that store changed since then, so the till updates its copy
/// in place instead of downloading it again; those that no longer sell come back as removed ids.
/// </summary>
[RequiresPermission(Permissions.Pos.Sell)]
public record GetPosItemsSnapshotQuery(
    Guid StoreId, DateTime? ChangedSince = null, string? Cursor = null, int Limit = Paging.MaxBulkPageSize)
    : IRequest<PosItemsSnapshotPageDto>, ICursorQuery;
