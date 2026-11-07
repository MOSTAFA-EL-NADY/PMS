using System.Globalization;
using PMS.Domain.Entities;

namespace PMS.Application.Features.Purchasing.Common;

/// <summary>The purchase order list filters — shared by the list and its status counts so the tiles match the rows.</summary>
internal static class PurchaseOrderFilters
{
    /// <summary>How PO numbers are shown ("PO-12"); searching with it matches the number only.</summary>
    private const string NumberPrefix = "po-";

    /// <summary><paramref name="search"/>: "PO-12" or a bare 12 is that order; other text matches the supplier name.</summary>
    public static IQueryable<PurchaseOrder> Apply(
        this IQueryable<PurchaseOrder> query, Guid? supplierId, Guid? storeId, string? search)
    {
        if (supplierId is { } sup && sup != Guid.Empty)
            query = query.Where(o => o.SupplierId == sup);
        if (storeId is { } store && store != Guid.Empty)
            query = query.Where(o => o.StoreId == store);

        if (string.IsNullOrWhiteSpace(search)) return query;

        var term = search.Trim().ToLower();
        if (term.StartsWith(NumberPrefix))
        {
            var number = ParseNumber(term[NumberPrefix.Length..]);
            return query.Where(o => o.PoNumber == number);
        }
        var bare = ParseNumber(term);
        return query.Where(o => o.PoNumber == bare || o.Supplier!.Name.ToLower().Contains(term));
    }

    private static long? ParseNumber(string digits)
        => long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
}
