using FluentValidation;
using PMS.Application.Features.ProductManagement.Common;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.ProductManagement.CreateCategory;

public class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(FieldLengths.CategoryName);

        RuleFor(x => x.Attributes!.Count)
            .LessThanOrEqualTo(CategoryLimits.MaxAttributesOnCreate)
            .WithName("attributes")
            .When(x => x.Attributes is not null);

        RuleForEach(x => x.Attributes).ChildRules(a =>
        {
            a.RuleFor(x => x.Label).NotEmpty().MaximumLength(FieldLengths.AttributeLabel);
            a.RuleFor(x => x.Key).MaximumLength(FieldLengths.AttributeKey);
            // The same rule as AddAttribute: only letters, marks, digits, _ and - survive normalization.
            a.RuleFor(x => KeyOf(x)).Must(key => key.Length > 0)
                .WithName("key")
                .WithMessage("Attribute key is required.")
                .WithErrorCode(ErrorCodes.Category.AttributeKeyRequired)
                .When(x => !string.IsNullOrWhiteSpace(x.Label));
        }).When(x => x.Attributes is not null);

        RuleFor(x => x.Attributes)
            .Must(list => list!.Select(KeyOf).Where(k => k.Length > 0).GroupBy(k => k).All(g => g.Count() == 1))
            .WithMessage("The same attribute appears twice.")
            .WithErrorCode(ErrorCodes.Category.DuplicateAttribute)
            .WithState(x => new Dictionary<string, object?>
            {
                ["key"] = x.Attributes!.Select(KeyOf).Where(k => k.Length > 0).GroupBy(k => k).First(g => g.Count() > 1).Key,
            })
            .When(x => x.Attributes is not null);
    }

    /// <summary>The key an attribute will be stored under.</summary>
    public static string KeyOf(NewCategoryAttribute a) => AttributeKey.Normalize(a.Key ?? a.Label ?? string.Empty);
}
