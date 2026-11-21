using FluentValidation;
using PMS.Application.Features.Expenses.Common;

namespace PMS.Application.Features.Expenses.UpdateRecurringExpense;

public class UpdateRecurringExpenseCommandValidator : AbstractValidator<UpdateRecurringExpenseCommand>
{
    public UpdateRecurringExpenseCommandValidator() => this.ValidateRecurring(x => x.Request);
}
