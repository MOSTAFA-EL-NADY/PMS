using FluentValidation;
using PMS.Application.Features.Expenses.Common;

namespace PMS.Application.Features.Expenses.CreateRecurringExpense;

public class CreateRecurringExpenseCommandValidator : AbstractValidator<CreateRecurringExpenseCommand>
{
    public CreateRecurringExpenseCommandValidator() => this.ValidateRecurring(x => x.Request);
}
