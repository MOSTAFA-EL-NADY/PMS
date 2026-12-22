using Microsoft.EntityFrameworkCore;
using PMS.SharedKernel.Common;

namespace PMS.Application.Common.Pagination;

public class Paginator : IPaginator
{
    public Task<PagedResult<T>> PaginateAsync<T>(IQueryable<T> query, IPagedQuery paging, CancellationToken ct)
        => PaginateAsync(query, paging, (page, token) => page.ToListAsync(token), ct);

    public async Task<PagedResult<TResult>> PaginateAsync<T, TResult>(
        IQueryable<T> query, IPagedQuery paging,
        Func<IQueryable<T>, CancellationToken, Task<List<TResult>>> load, CancellationToken ct)
    {
        var totalCount = await query.CountAsync(ct);
        var items = await load(query.Skip(RowsToSkip(paging)).Take(paging.PageSize), ct);
        return new PagedResult<TResult>(items, paging.Page, paging.PageSize, totalCount);
    }

    public PagedResult<T> Paginate<T>(IReadOnlyList<T> ordered, IPagedQuery paging)
        => new(ordered.Skip(RowsToSkip(paging)).Take(paging.PageSize).ToList(),
            paging.Page, paging.PageSize, ordered.Count);

    /// <summary>
    /// (page - 1) × page size, worked out in 64 bits: a 32-bit product overflows to a negative
    /// offset (regression B16). The validator keeps the page under <see cref="Paging.MaxPage"/>;
    /// past it anyway, the page is simply empty.
    /// </summary>
    private static int RowsToSkip(IPagedQuery paging)
        => (int)Math.Clamp(((long)paging.Page - 1) * paging.PageSize, 0, int.MaxValue);
}
