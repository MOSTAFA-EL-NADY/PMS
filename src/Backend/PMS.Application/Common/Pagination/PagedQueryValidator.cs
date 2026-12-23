using FluentValidation;

namespace PMS.Application.Common.Pagination;

/// <summary>
/// Base validator for every <see cref="IPagedQuery"/>: rejects a bad page or page size with a
/// coded validation error (400) instead of letting each handler silently clamp it. Derive the
/// query's own validator from this and add its other rules in the constructor.
/// </summary>
public abstract class PagedQueryValidator<T> : AbstractValidator<T> where T : IPagedQuery
{
    protected PagedQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(Paging.FirstPage).LessThanOrEqualTo(Paging.MaxPage);
        RuleFor(x => x.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }
}
