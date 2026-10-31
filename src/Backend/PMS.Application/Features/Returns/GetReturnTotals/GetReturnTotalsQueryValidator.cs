using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Application.Features.Returns.GetReturnTotals;

public class GetReturnTotalsQueryValidator : AbstractValidator<GetReturnTotalsQuery>
{
    public GetReturnTotalsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
        RuleFor(x => x.To).GreaterThan(x => x.From).When(x => x.From.HasValue && x.To.HasValue);
    }
}
