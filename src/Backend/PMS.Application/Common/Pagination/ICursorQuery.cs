using FluentValidation;
using PMS.SharedKernel.Common;

namespace PMS.Application.Common.Pagination;

/// <summary>
/// A query that returns one page of a bulk list, keyset-paged: each page is "the next
/// <see cref="Limit"/> rows after <see cref="Cursor"/>", in the order of a key the database can seek
/// to. No COUNT and no OFFSET, so the hundredth page costs what the first does. Its validator derives
/// from <see cref="CursorQueryValidator{T}"/> and its handler pages through <see cref="CursorPaging"/>.
/// </summary>
public interface ICursorQuery
{
    /// <summary>The <see cref="CursorPage{T}.Next"/> of the previous page; null for the first.</summary>
    string? Cursor { get; }
    int Limit { get; }
}

/// <summary>Rejects a bad limit or a cursor the API didn't hand out, with coded 400s.</summary>
public abstract class CursorQueryValidator<T> : AbstractValidator<T> where T : ICursorQuery
{
    protected CursorQueryValidator(int maxLimit = Paging.MaxBulkPageSize)
    {
        RuleFor(x => x.Limit).InclusiveBetween(1, maxLimit);
        RuleFor(x => x.Cursor)
            .Must(c => CursorKey.TryDecode(c, out _))
            .When(x => x.Cursor is not null)
            .WithErrorCode(ErrorCodes.Common.InvalidCursor)
            .WithMessage("The cursor is not one this list handed out.");
    }
}
