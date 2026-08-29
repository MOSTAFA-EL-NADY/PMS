using FluentValidation;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Common;

/// <summary>Shared by the create and update command validators so both enforce the same shape.</summary>
public class SaveProductRequestValidator : AbstractValidator<SaveProductRequest>
{
    public SaveProductRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Category).NotEmpty();
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Cost).GreaterThanOrEqualTo(0);

        // Legacy single-variant path: the scalar SKU is only required when no variant list is sent.
        When(x => x.Variants.Count == 0, () =>
        {
            RuleFor(x => x.Sku).NotEmpty().MaximumLength(64);
            RuleFor(x => x.Barcode).MaximumLength(64);
        });

        RuleForEach(x => x.Variants).SetValidator(new SaveVariantRequestValidator());
    }
}

public class SaveVariantRequestValidator : AbstractValidator<SaveVariantRequest>
{
    public SaveVariantRequestValidator()
    {
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Barcode).MaximumLength(64);
        RuleFor(x => x.CostPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SellingPrice).GreaterThanOrEqualTo(0);
    }
}
