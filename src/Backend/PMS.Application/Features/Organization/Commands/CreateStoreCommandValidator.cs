using FluentValidation;

namespace PMS.Application.Features.Organization.Commands;

public class CreateStoreCommandValidator : AbstractValidator<CreateStoreCommand>
{
    public CreateStoreCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Request.Address).MaximumLength(500);
    }
}
