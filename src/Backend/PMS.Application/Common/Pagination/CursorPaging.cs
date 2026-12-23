using Microsoft.EntityFrameworkCore;
using PMS.SharedKernel.Common;

namespace PMS.Application.Common.Pagination;

/// <summary>
/// The one place a bulk list takes its page: the handler builds the query already filtered past
/// the cursor and ordered by its key; this takes one row more than asked, only to know whether a
/// next page exists, and turns the last row's key into <see cref="CursorPage{T}.Next"/>.
/// </summary>
public static class CursorPaging
{
    public static async Task<CursorPage<TResult>> TakeAsync<T, TResult>(
        IQueryable<T> orderedAfterCursor, ICursorQuery paging,
        Func<IQueryable<T>, CancellationToken, Task<List<TResult>>> load,
        Func<TResult, CursorKey> keyOf, CancellationToken ct)
    {
        var rows = await load(orderedAfterCursor.Take(paging.Limit + 1), ct);
        var more = rows.Count > paging.Limit;
        if (more) rows.RemoveAt(rows.Count - 1);
        return new CursorPage<TResult>
        {
            Items = rows,
            Next = more && rows.Count > 0 ? keyOf(rows[^1]).Encode() : null
        };
    }

    /// <summary>
    /// As above, for rows that are shaped after the key is read (the key is an exact sum that the
    /// row shown to the user carries rounded): takes the page as-is, then maps it.
    /// </summary>
    public static async Task<CursorPage<TResult>> TakeAsync<T, TResult>(
        IQueryable<T> orderedAfterCursor, ICursorQuery paging, Func<T, CursorKey> keyOf,
        Func<List<T>, CancellationToken, Task<List<TResult>>> map, CancellationToken ct)
    {
        var page = await TakeAsync(orderedAfterCursor, paging, (rows, token) => rows.ToListAsync(token), keyOf, ct);
        return new CursorPage<TResult> { Items = await map(page.Items.ToList(), ct), Next = page.Next };
    }
}
