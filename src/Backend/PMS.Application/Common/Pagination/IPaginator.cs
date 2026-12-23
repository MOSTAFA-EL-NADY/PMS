using PMS.SharedKernel.Common;

namespace PMS.Application.Common.Pagination;

/// <summary>
/// The one place lists are paged: counts the filtered query, takes the requested page and wraps
/// it in a <see cref="PagedResult{T}"/>. Handlers only build the filtered, ORDERED query.
/// The page and page size are already valid here — <see cref="PagedQueryValidator{T}"/> ran first.
/// </summary>
public interface IPaginator
{
    /// <summary>Pages <paramref name="query"/> (which must be ordered) and loads the page as-is.</summary>
    Task<PagedResult<T>> PaginateAsync<T>(IQueryable<T> query, IPagedQuery paging, CancellationToken ct);

    /// <summary>
    /// Pages <paramref name="query"/> (which must be ordered) and loads the page with
    /// <paramref name="load"/> — for shapes that need their own projection or in-memory mapping.
    /// </summary>
    Task<PagedResult<TResult>> PaginateAsync<T, TResult>(
        IQueryable<T> query, IPagedQuery paging,
        Func<IQueryable<T>, CancellationToken, Task<List<TResult>>> load, CancellationToken ct);

    /// <summary>
    /// For a long list that is cheaper to count another way than to count its rows (the stock list,
    /// regression B04): <paramref name="count"/> gives the total, and a page in the second half is
    /// read from the end through <paramref name="reversed"/> (the same rows in the opposite order),
    /// so the last page costs what the first one does. The page comes back in
    /// <paramref name="ordered"/>'s order.
    /// </summary>
    Task<PagedResult<TResult>> PaginateAsync<T, TResult>(
        IQueryable<T> ordered, IQueryable<T> reversed, IPagedQuery paging, Func<CancellationToken, Task<int>> count,
        Func<IQueryable<T>, CancellationToken, Task<List<TResult>>> load, CancellationToken ct);

    /// <summary>
    /// Pages a list that doesn't come from the database (files in a folder), already ordered.
    /// </summary>
    PagedResult<T> Paginate<T>(IReadOnlyList<T> ordered, IPagedQuery paging);

    /// <summary>
    /// Pages a list already read from the database (a short report, or one whose rows need a
    /// per-row figure that is cheaper to work out once than to sort and count in SQL), and loads
    /// the page with <paramref name="load"/>.
    /// </summary>
    Task<PagedResult<TResult>> PaginateAsync<T, TResult>(
        IReadOnlyList<T> ordered, IPagedQuery paging,
        Func<List<T>, CancellationToken, Task<List<TResult>>> load, CancellationToken ct);
}
