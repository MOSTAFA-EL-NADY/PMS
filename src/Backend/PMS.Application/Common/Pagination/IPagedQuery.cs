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

/// <summary>
/// Every paging number in the API. Controllers and queries use these as their defaults, so a
/// default changes here and nowhere else.
/// </summary>
public static class Paging
{
    public const int FirstPage = 1;

    /// <summary>Largest page any list endpoint returns.</summary>
    public const int MaxPageSize = 200;

    /// <summary>Default for lists without a more specific default below.</summary>
    public const int DefaultPageSize = 50;

    public const int InventoryPageSize = 100;

    /// <summary>The POS product grid shows more tiles per page than a table shows rows.</summary>
    public const int PosGridPageSize = 60;

    /// <summary>Rows per page of a report table (products, categories, stores, stock).</summary>
    public const int ReportPageSize = 25;

    /// <summary>
    /// Largest page of a bulk (cursor) list — the endpoints that hand a whole set to a client that
    /// needs all of it (the till's offline copy, labels, exports). Ordinary lists stay at <see cref="MaxPageSize"/>.
    /// </summary>
    public const int MaxBulkPageSize = 5000;
}
