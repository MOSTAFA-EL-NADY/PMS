using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Application.Features.Organization.CreateStore;

public class CreateStoreCommandValidator : AbstractValidator<CreateStoreCommand>
{
    public CreateStoreCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(FieldLengths.StoreName);
        RuleFor(x => x.Request.Address).MaximumLength(FieldLengths.Address);
    }
}
