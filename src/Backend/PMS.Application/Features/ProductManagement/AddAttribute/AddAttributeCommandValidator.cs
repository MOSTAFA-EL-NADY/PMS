using FluentValidation;
using PMS.Application.Features.ProductManagement.Common;
using PMS.SharedKernel.Common;
using PMS.Domain.Common;

namespace PMS.Application.Features.ProductManagement.AddAttribute;

public class AddAttributeCommandValidator : AbstractValidator<AddAttributeCommand>
{
    public AddAttributeCommandValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.Key).NotEmpty().MaximumLength(FieldLengths.AttributeKey)
            // Only letters, marks, digits, _ and - survive normalization; "!!!" leaves nothing.
            .Must(key => AttributeKey.Normalize(key).Length > 0)
            .WithMessage("Attribute key is required.")
            .WithErrorCode(ErrorCodes.Category.AttributeKeyRequired);
        RuleFor(x => x.Label).NotEmpty().MaximumLength(FieldLengths.AttributeLabel);
    }
}
