using FluentValidation;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.Common;

/// <summary>Request rules shared by creating and editing a draft purchase order, and by recording a supplier invoice.</summary>
internal static class PurchaseOrderRules
{
    public static void Validate<T>(this AbstractValidator<T> v, Func<T, SavePurchaseOrderRequest> request)
    {
        v.RuleFor(x => request(x).SupplierId).NotEmpty();
        v.RuleFor(x => request(x).StoreId).NotEmpty();
        v.RuleFor(x => request(x).Notes).MaximumLength(FieldLengths.PurchaseOrderNotes);
        v.ValidateLines(request);
    }

    /// <summary>The lines of a purchase: at least one, each item once, quantities and costs in range.</summary>
    public static void ValidateLines<T>(this AbstractValidator<T> v, Func<T, IPurchaseLinesRequest> request)
    {
        v.RuleFor(x => request(x).Lines).NotEmpty()
            .WithMessage("A purchase order needs at least one line.")
            .WithErrorCode(ErrorCodes.Purchase.NoLines);
        v.RuleFor(x => request(x).Lines.Count).LessThanOrEqualTo(PurchaseLimits.MaxLinesPerOrder);
        v.RuleFor(x => request(x).Lines)
            .Must(lines => lines.Select(l => l.VariantId).Distinct().Count() == lines.Count)
            .When(x => request(x).Lines.Count > 0)
            .WithMessage("The same item appears twice on the purchase order.")
            .WithErrorCode(ErrorCodes.Purchase.DuplicateVariant);
        v.RuleForEach(x => request(x).Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.VariantId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0).LessThanOrEqualTo(PurchaseLimits.MaxLineQuantity);
            line.RuleFor(l => l.UnitCost).GreaterThanOrEqualTo(0)
                .PrecisionScale(DecimalPrecision.AmountDigits, DecimalPrecision.PriceScale, ignoreTrailingZeros: true);
        });
    }
}
