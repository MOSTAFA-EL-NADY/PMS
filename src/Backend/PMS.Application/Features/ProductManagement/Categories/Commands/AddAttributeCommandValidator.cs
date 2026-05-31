using FluentValidation;

namespace PMS.Application.Features.ProductManagement.Commands;

public class AddAttributeCommandValidator : AbstractValidator<AddAttributeCommand>
{
    public AddAttributeCommandValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.Key).NotEmpty();
        RuleFor(x => x.Label).NotEmpty();
    }
}
