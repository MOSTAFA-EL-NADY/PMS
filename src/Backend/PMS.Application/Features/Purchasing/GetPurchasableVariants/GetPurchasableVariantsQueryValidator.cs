using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Domain.Common;

namespace PMS.Application.Features.Purchasing.GetPurchasableVariants;

public class GetPurchasableVariantsQueryValidator : PagedQueryValidator<GetPurchasableVariantsQuery>
{
    public GetPurchasableVariantsQueryValidator() => RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
}
