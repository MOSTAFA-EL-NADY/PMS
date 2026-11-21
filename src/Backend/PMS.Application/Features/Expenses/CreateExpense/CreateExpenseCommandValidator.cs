using FluentValidation;
using PMS.Application.Features.Expenses.Common;

namespace PMS.Application.Features.Expenses.CreateExpense;

public class CreateExpenseCommandValidator : AbstractValidator<CreateExpenseCommand>
{
    public CreateExpenseCommandValidator()
    {
        this.ValidateCommon(x => x.Request.Amount, x => x.Request.Category, x => x.Request.Note);
        RuleFor(x => x.Request.Date).NotEmpty();
    }
}
