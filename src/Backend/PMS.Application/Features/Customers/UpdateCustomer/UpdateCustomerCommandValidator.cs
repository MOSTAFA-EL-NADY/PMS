using FluentValidation;
using PMS.Application.Features.Customers.Common;

namespace PMS.Application.Features.Customers.UpdateCustomer;

public class UpdateCustomerCommandValidator : AbstractValidator<UpdateCustomerCommand>
{
    public UpdateCustomerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        this.Validate(x => x.Request);
    }
}
