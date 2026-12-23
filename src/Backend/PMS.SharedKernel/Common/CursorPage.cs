namespace PMS.SharedKernel.Common;

/// <summary>
/// One page of a bulk (cursor) list. No total and no page number: the client asks for the page
/// after <see cref="Next"/> until it is null. Used where a client needs the whole set (the till's
/// offline copy, labels, exports), so no page re-counts or skips the rows before it.
/// </summary>
public class CursorPage<T>
{
    public IReadOnlyList<T> Items { get; set; } = Array.Empty<T>();

    /// <summary>Pass back as <c>cursor</c> for the next page; null on the last page.</summary>
    public string? Next { get; set; }
}
