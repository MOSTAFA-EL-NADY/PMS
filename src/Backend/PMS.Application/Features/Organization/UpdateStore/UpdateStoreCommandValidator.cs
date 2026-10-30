using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Application.Features.Organization.UpdateStore;

public class UpdateStoreCommandValidator : AbstractValidator<UpdateStoreCommand>
{
    public UpdateStoreCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(FieldLengths.StoreName);
        RuleFor(x => x.Request.Address).MaximumLength(FieldLengths.Address);
    }
}
