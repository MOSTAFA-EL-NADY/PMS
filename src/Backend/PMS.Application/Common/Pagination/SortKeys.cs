using System.Linq.Expressions;
using FluentValidation;
using PMS.SharedKernel.Common;

namespace PMS.Application.Common.Pagination;

/// <summary>
/// A list the user can sort by a column (UX-02). <see cref="Sort"/> is one of the list's sort codes,
/// with a leading "-" for the other way round ("price", "-price"); null = the list's own order.
/// </summary>
public interface ISortedQuery
{
    string? Sort { get; }
}

/// <summary>
/// The columns one list can be sorted by: each code with the value it stands for. The database sorts,
/// over every matching row, before the page is taken.
/// </summary>
public sealed class SortKeys<T>
{
    private const char DescendingPrefix = '-';
    private readonly Dictionary<string, Func<IQueryable<T>, bool, bool, IOrderedQueryable<T>>> _keys = new(StringComparer.Ordinal);

    public SortKeys<T> Add<TKey>(string code, Expression<Func<T, TKey>> value)
    {
        _keys.Add(code, (rows, descending, _) => descending ? rows.OrderByDescending(value) : rows.OrderBy(value));
        return this;
    }

    /// <summary>A value some rows don't have (<paramref name="missing"/>): those come last, whichever way it is sorted.</summary>
    public SortKeys<T> Add<TKey>(string code, Expression<Func<T, TKey>> value, Expression<Func<T, bool>> missing)
    {
        _keys.Add(code, (rows, descending, reversed) =>
        {
            var first = reversed ? rows.OrderByDescending(missing) : rows.OrderBy(missing);
            return descending ? first.ThenByDescending(value) : first.ThenBy(value);
        });
        return this;
    }

    public bool Knows(string? sort) => sort is not null && _keys.ContainsKey(CodeOf(sort));

    public static string CodeOf(string sort) => sort.StartsWith(DescendingPrefix) ? sort[1..] : sort;

    /// <summary>
    /// The rows in the chosen order, or null without one. <paramref name="reversed"/> gives exactly the
    /// opposite order. The caller adds what decides between equal rows, so pages never overlap.
    /// </summary>
    public IOrderedQueryable<T>? Order(IQueryable<T> rows, string? sort, bool reversed = false)
        => Knows(sort) ? _keys[CodeOf(sort!)](rows, sort!.StartsWith(DescendingPrefix) != reversed, reversed) : null;
}

public static class SortValidation
{
    /// <summary>An unknown sort code is refused (400 <c>VALIDATION.INVALID_OPTION</c>), never ignored.</summary>
    public static void RuleForSort<TQuery, T>(this AbstractValidator<TQuery> validator, SortKeys<T> keys)
        where TQuery : ISortedQuery
        => validator.RuleFor(x => x.Sort)
            .Must(keys.Knows)
            .When(x => !string.IsNullOrEmpty(x.Sort))
            .WithErrorCode(ErrorCodes.Validation.InvalidOption);
}
