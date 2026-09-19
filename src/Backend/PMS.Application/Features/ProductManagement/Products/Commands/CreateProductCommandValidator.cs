using FluentValidation;
using PMS.Application.Features.ProductManagement.Common;

namespace PMS.Application.Features.ProductManagement.Commands;

public class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().SetValidator(new SaveProductRequestValidator());
    }
}
