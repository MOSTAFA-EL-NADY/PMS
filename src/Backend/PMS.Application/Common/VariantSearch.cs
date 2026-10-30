using PMS.Domain.Entities;

namespace PMS.Application.Common;

/// <summary>Substring search over variants by product name, SKU and (optionally) barcode.</summary>
public static class VariantSearch
{
    /// <summary>
    /// Keeps the variants whose product name or SKU (or barcode) contains <paramref name="search"/>.
    ///
    /// Written as <c>Id IN (… UNION …)</c> on purpose: a single <c>name OR sku</c> predicate spans
    /// the Products/ProductVariants join, so PostgreSQL can use neither trigram index and scans
    /// every variant of the tenant. Each UNION branch hits its own trigram GIN index
    /// (see the SearchAndOrderingIndexes migration).
    ///
    /// Lower-casing is a no-op for scripts without case (Arabic, CJK), so any-language names
    /// match as typed.
    /// </summary>
    public static IQueryable<ProductVariant> MatchingSearch(
        this IQueryable<ProductVariant> query, IQueryable<ProductVariant> allVariants, string? search, bool includeBarcode)
    {
        if (string.IsNullOrWhiteSpace(search))
            return query;

        var term = search.Trim().ToLower();
        var byName = allVariants.Where(v => v.Product!.Name.ToLower().Contains(term)).Select(v => v.Id);
        var byCode = includeBarcode
            ? allVariants.Where(v => v.Sku.ToLower().Contains(term) || (v.Barcode != null && v.Barcode.Contains(term)))
            : allVariants.Where(v => v.Sku.ToLower().Contains(term));
        var matching = byName.Union(byCode.Select(v => v.Id));

        return query.Where(v => matching.Contains(v.Id));
    }
}
