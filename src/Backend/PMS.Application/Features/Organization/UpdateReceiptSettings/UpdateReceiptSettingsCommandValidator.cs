using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Application.Features.Organization.UpdateReceiptSettings;

public class UpdateReceiptSettingsCommandValidator : AbstractValidator<UpdateReceiptSettingsCommand>
{
    public UpdateReceiptSettingsCommandValidator()
    {
        RuleFor(x => x.Request.HeaderNote).MaximumLength(FieldLengths.ReceiptHeaderNote).OverridePropertyName("HeaderNote");
        RuleFor(x => x.Request.FooterMessage).MaximumLength(FieldLengths.ReceiptFooterMessage).OverridePropertyName("FooterMessage");
    }
}
