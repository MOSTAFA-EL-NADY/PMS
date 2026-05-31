using FluentValidation;

namespace PMS.Application.Features.ProductManagement.Commands;

public class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Request.Category).NotEmpty();
        RuleFor(x => x.Request.Sku).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Request.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Request.Cost).GreaterThanOrEqualTo(0);
    }
}
