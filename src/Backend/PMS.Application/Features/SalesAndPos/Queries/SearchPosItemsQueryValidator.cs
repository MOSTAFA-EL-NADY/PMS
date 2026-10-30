using FluentValidation;
using PMS.Application.Common.Pagination;

namespace PMS.Application.Features.SalesAndPos.Queries;

public class SearchPosItemsQueryValidator : PagedQueryValidator<SearchPosItemsQuery>
{
    public SearchPosItemsQueryValidator()
    {
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.Search).MaximumLength(200);
    }
}
