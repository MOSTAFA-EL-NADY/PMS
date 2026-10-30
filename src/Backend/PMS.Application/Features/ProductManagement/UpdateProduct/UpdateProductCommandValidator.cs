using FluentValidation;
using PMS.Application.Features.ProductManagement.Common;

namespace PMS.Application.Features.ProductManagement.UpdateProduct;

public class UpdateProductCommandValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Request).NotNull().SetValidator(new SaveProductRequestValidator());
    }
}
