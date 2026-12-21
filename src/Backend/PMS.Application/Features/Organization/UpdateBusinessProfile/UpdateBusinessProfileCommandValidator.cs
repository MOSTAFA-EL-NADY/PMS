using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Application.Features.Organization.UpdateBusinessProfile;

public class UpdateBusinessProfileCommandValidator : AbstractValidator<UpdateBusinessProfileCommand>
{
    public UpdateBusinessProfileCommandValidator()
    {
        // NotEmpty also refuses a name of spaces only.
        RuleFor(x => x.Request.BusinessName).NotEmpty().MaximumLength(FieldLengths.TenantName)
            .OverridePropertyName("BusinessName");
        RuleFor(x => x.Request.ContactPhone).MaximumLength(FieldLengths.Phone)
            .OverridePropertyName("ContactPhone");
    }
}
