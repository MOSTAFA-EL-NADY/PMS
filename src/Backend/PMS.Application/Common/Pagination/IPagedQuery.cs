namespace PMS.Application.Common.Pagination;

/// <summary>
/// A query that returns one page of a list. Implementing it is all a query needs: its validator
/// derives from <see cref="PagedQueryValidator{T}"/> and its handler pages through <see cref="IPaginator"/>.
/// </summary>
public interface IPagedQuery
{
    /// <summary>1-based page number.</summary>
    int Page { get; }
    int PageSize { get; }
}

public static class Paging
{
    /// <summary>Largest page any list endpoint returns.</summary>
    public const int MaxPageSize = 200;
}
