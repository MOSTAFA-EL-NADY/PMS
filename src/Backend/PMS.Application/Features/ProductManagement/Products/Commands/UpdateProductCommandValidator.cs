using FluentValidation;

namespace PMS.Application.Features.ProductManagement.Commands;

public class UpdateProductCommandValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Request.Category).NotEmpty();
        RuleFor(x => x.Request.Sku).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Request.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Request.Cost).GreaterThanOrEqualTo(0);
    }
}
