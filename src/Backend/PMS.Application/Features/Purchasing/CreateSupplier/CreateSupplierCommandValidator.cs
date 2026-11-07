using FluentValidation;
using PMS.Application.Features.Purchasing.Common;

namespace PMS.Application.Features.Purchasing.CreateSupplier;

public class CreateSupplierCommandValidator : AbstractValidator<CreateSupplierCommand>
{
    public CreateSupplierCommandValidator() => this.Validate(x => x.Request);
}
