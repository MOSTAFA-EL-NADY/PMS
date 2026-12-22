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
        var items = await load(query.Skip((paging.Page - 1) * paging.PageSize).Take(paging.PageSize), ct);
        return new PagedResult<TResult>(items, paging.Page, paging.PageSize, totalCount);
    }

    public PagedResult<T> Paginate<T>(IReadOnlyList<T> ordered, IPagedQuery paging)
        => new(ordered.Skip((paging.Page - 1) * paging.PageSize).Take(paging.PageSize).ToList(),
            paging.Page, paging.PageSize, ordered.Count);
}
