using System.Globalization;
using PMS.Application.Common.Security;
using PMS.Domain.Entities;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Returns.Common;

/// <summary>The returns list filters — shared by the list and its totals so the KPIs match the rows.</summary>
internal static class ReturnFilters
{
    /// <summary>How return numbers are shown ("R-12"); searching with it matches the return number only.</summary>
    private const string ReturnPrefix = "r-";
    /// <summary>How receipts show their number ("#42"); searching with it matches the original sale only.</summary>
    private const string ReceiptPrefix = "#";

    /// <summary>
    /// <paramref name="search"/>: "R-12" is return 12, "#42" the returns of receipt 42; a bare whole
    /// number is either of them or part of a product name / SKU; other text matches product or SKU.
    /// </summary>
    /// <summary>
    /// Without <c>sales.view.all</c> a user sees the returns they took themselves, as the sales list
    /// shows a cashier their own sales.
    /// </summary>
    public static async Task<IQueryable<SalesReturn>> VisibleToAsync(
        this IQueryable<SalesReturn> query, ICurrentUserPermissions permissions, CancellationToken ct)
    {
        var access = await permissions.GetAccessAsync(ct);
        if (access.Has(Permissions.Sales.ViewAll)) return query;
        var me = access.UserId;
        return query.Where(r => r.UserId == me);
    }

    public static IQueryable<SalesReturn> Apply(
        this IQueryable<SalesReturn> query, Guid? storeId, DateTime? from, DateTime? to, string? search)
    {
        if (storeId is { } id && id != Guid.Empty)
            query = query.Where(r => r.StoreId == id);
        if (from is { } f)
            query = query.Where(r => r.ReturnDateTime >= f);
        if (to is { } t)
            query = query.Where(r => r.ReturnDateTime < t);

        if (string.IsNullOrWhiteSpace(search)) return query;

        var term = search.Trim().ToLower();
        if (term.StartsWith(ReturnPrefix))
        {
            var number = ParseNumber(term[ReturnPrefix.Length..]);
            return query.Where(r => r.ReturnNumber == number);
        }
        if (term.StartsWith(ReceiptPrefix))
        {
            var number = ParseNumber(term[ReceiptPrefix.Length..]);
            return query.Where(r => r.OriginalOrder!.ReceiptNumber == number);
        }
        var bare = ParseNumber(term);
        return query.Where(r => r.ReturnNumber == bare || r.OriginalOrder!.ReceiptNumber == bare
            || r.Lines.Any(l => l.ProductName.ToLower().Contains(term) || l.Sku.ToLower().Contains(term)));
    }

    private static long? ParseNumber(string digits)
        => long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
}
