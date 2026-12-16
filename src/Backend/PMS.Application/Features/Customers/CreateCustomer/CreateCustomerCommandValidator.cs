using FluentValidation;
using PMS.Application.Features.Customers.Common;

namespace PMS.Application.Features.Customers.CreateCustomer;

public class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator() => this.Validate(x => x.Request);
}
