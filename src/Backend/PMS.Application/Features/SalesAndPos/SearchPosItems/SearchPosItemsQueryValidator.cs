using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Domain.Common;

namespace PMS.Application.Features.SalesAndPos.SearchPosItems;

public class SearchPosItemsQueryValidator : PagedQueryValidator<SearchPosItemsQuery>
{
    public SearchPosItemsQueryValidator()
    {
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
    }
}
