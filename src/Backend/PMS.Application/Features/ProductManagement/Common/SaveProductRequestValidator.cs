using FluentValidation;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.Domain.Common;

namespace PMS.Application.Features.ProductManagement.Common;

/// <summary>Shared by the create and update command validators so both enforce the same shape.</summary>
public class SaveProductRequestValidator : AbstractValidator<SaveProductRequest>
{
    public SaveProductRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(FieldLengths.ProductName);
        RuleFor(x => x.Description).MaximumLength(FieldLengths.ProductDescription);
        RuleFor(x => x.Category).NotEmpty();
        // Anything else used to be saved as Active without a word.
        RuleFor(x => x.Status)
            .Must(s => s.Equals("active", StringComparison.OrdinalIgnoreCase) || s.Equals("draft", StringComparison.OrdinalIgnoreCase))
            .WithMessage(x => $"Unknown product status '{x.Status}'.")
            .WithErrorCode(ErrorCodes.Product.InvalidStatus)
            .WithState(x => new Dictionary<string, object?> { ["status"] = x.Status });
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Cost).GreaterThanOrEqualTo(0);

        // Legacy single-variant path: the scalar SKU is only required when no variant list is sent.
        When(x => x.Variants.Count == 0, () =>
        {
            RuleFor(x => x.Sku).NotEmpty().MaximumLength(FieldLengths.Sku);
            RuleFor(x => x.Barcode).MaximumLength(FieldLengths.Barcode);
        });

        RuleForEach(x => x.Variants).SetValidator(new SaveVariantRequestValidator());

        // Two variants of the same request can't share a SKU or barcode (case-insensitive).
        RuleFor(x => x.Variants)
            .Must(v => FirstDuplicate(v.Select(x => x.Sku)) is null)
            .WithMessage(x => $"SKU '{FirstDuplicate(x.Variants.Select(v => v.Sku))}' is used by more than one variant.")
            .WithErrorCode(ErrorCodes.Product.SkuDuplicateInRequest)
            .WithState(x => new Dictionary<string, object?> { ["sku"] = FirstDuplicate(x.Variants.Select(v => v.Sku)) });
        RuleFor(x => x.Variants)
            .Must(v => FirstDuplicate(v.Select(x => x.Barcode)) is null)
            .WithMessage(x => $"Barcode '{FirstDuplicate(x.Variants.Select(v => v.Barcode))}' is used by more than one variant.")
            .WithErrorCode(ErrorCodes.Product.BarcodeDuplicateInRequest)
            .WithState(x => new Dictionary<string, object?> { ["barcode"] = FirstDuplicate(x.Variants.Select(v => v.Barcode)) });
    }

    /// <summary>The first value (trimmed, ignoring blanks) that appears more than once, or null.</summary>
    private static string? FirstDuplicate(IEnumerable<string?> values) => values
        .Select(v => v?.Trim())
        .Where(v => !string.IsNullOrEmpty(v))
        .GroupBy(v => v!, StringComparer.OrdinalIgnoreCase)
        .FirstOrDefault(g => g.Count() > 1)?.Key;
}

public class SaveVariantRequestValidator : AbstractValidator<SaveVariantRequest>
{
    public SaveVariantRequestValidator()
    {
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(FieldLengths.Sku);
        RuleFor(x => x.Barcode).MaximumLength(FieldLengths.Barcode);
        RuleFor(x => x.CostPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SellingPrice).GreaterThanOrEqualTo(0);
    }
}
