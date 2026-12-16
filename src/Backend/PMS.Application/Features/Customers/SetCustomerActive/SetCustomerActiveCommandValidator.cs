using FluentValidation;

namespace PMS.Application.Features.Customers.SetCustomerActive;

public class SetCustomerActiveCommandValidator : AbstractValidator<SetCustomerActiveCommand>
{
    public SetCustomerActiveCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}
