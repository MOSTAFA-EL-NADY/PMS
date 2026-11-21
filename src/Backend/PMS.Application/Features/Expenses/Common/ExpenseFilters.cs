using PMS.Application.Common;
using PMS.Domain.Entities;

namespace PMS.Application.Features.Expenses.Common;

public static class ExpenseFilters
{
    /// <summary>
    /// Expenses dated [<paramref name="from"/>, <paramref name="to"/>] (both included), of one store
    /// (business-wide ones excluded) or all, one category, or matching <paramref name="search"/> in
    /// category or note (any language).
    /// </summary>
    public static IQueryable<Expense> Apply(this IQueryable<Expense> query,
        DateOnly? from, DateOnly? to, Guid? storeId, string? category, string? search)
    {
        if (from is { } f) query = query.Where(e => e.Date >= f);
        if (to is { } t) query = query.Where(e => e.Date <= t);
        if (ExpenseRules.StoreOrNull(storeId) is { } store) query = query.Where(e => e.StoreId == store);
        if (ListFilters.IsSet(category))
        {
            var c = ExpenseRules.NormalizeCategory(category!);
            query = query.Where(e => e.Category == c);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(e => e.Category.ToLower().Contains(term) || (e.Note != null && e.Note.ToLower().Contains(term)));
        }
        return query;
    }
}
