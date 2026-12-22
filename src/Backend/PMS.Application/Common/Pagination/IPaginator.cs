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
    /// Pages a list that doesn't come from the database (files in a folder), already ordered.
    /// </summary>
    PagedResult<T> Paginate<T>(IReadOnlyList<T> ordered, IPagedQuery paging);
}
