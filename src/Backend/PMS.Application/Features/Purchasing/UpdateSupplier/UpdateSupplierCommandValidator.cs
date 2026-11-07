using FluentValidation;
using PMS.Application.Features.Purchasing.Common;

namespace PMS.Application.Features.Purchasing.UpdateSupplier;

public class UpdateSupplierCommandValidator : AbstractValidator<UpdateSupplierCommand>
{
    public UpdateSupplierCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        this.Validate(x => x.Request);
    }
}
