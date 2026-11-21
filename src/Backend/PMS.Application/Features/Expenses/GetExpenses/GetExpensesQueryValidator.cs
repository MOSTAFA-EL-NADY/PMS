using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Domain.Common;

namespace PMS.Application.Features.Expenses.GetExpenses;

public class GetExpensesQueryValidator : PagedQueryValidator<GetExpensesQuery>
{
    public GetExpensesQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
        RuleFor(x => x.Category).MaximumLength(FieldLengths.ExpenseCategory);
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).When(x => x.From.HasValue && x.To.HasValue);
    }
}
