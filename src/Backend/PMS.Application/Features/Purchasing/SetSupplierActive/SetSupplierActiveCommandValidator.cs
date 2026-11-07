using FluentValidation;

namespace PMS.Application.Features.Purchasing.SetSupplierActive;

public class SetSupplierActiveCommandValidator : AbstractValidator<SetSupplierActiveCommand>
{
    public SetSupplierActiveCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}
