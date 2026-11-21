using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Application.Features.Expenses.GetExpenseTotals;

public class GetExpenseTotalsQueryValidator : AbstractValidator<GetExpenseTotalsQuery>
{
    public GetExpenseTotalsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
        RuleFor(x => x.Category).MaximumLength(FieldLengths.ExpenseCategory);
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).When(x => x.From.HasValue && x.To.HasValue);
    }
}
