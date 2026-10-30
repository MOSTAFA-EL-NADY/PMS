using FluentValidation;
using PMS.Application.Features.ProductManagement.Common;

namespace PMS.Application.Features.ProductManagement.CreateProduct;

public class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().SetValidator(new SaveProductRequestValidator());
    }
}
