using FluentValidation;

namespace PMS.Application.Features.SalesAndPos.Queries;

public class SearchPosItemsQueryValidator : AbstractValidator<SearchPosItemsQuery>
{
    public SearchPosItemsQueryValidator()
    {
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 200);
    }
}
