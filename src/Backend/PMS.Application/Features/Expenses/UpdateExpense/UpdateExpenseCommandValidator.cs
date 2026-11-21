using FluentValidation;
using PMS.Application.Features.Expenses.Common;

namespace PMS.Application.Features.Expenses.UpdateExpense;

public class UpdateExpenseCommandValidator : AbstractValidator<UpdateExpenseCommand>
{
    public UpdateExpenseCommandValidator()
    {
        this.ValidateCommon(x => x.Request.Amount, x => x.Request.Category, x => x.Request.Note);
        RuleFor(x => x.Request.Date).NotEmpty();
    }
}
