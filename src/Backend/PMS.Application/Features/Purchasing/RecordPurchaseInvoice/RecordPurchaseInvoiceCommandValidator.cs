using FluentValidation;
using PMS.Application.Features.Purchasing.Common;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Purchasing.RecordPurchaseInvoice;

public class RecordPurchaseInvoiceCommandValidator : AbstractValidator<RecordPurchaseInvoiceCommand>
{
    public RecordPurchaseInvoiceCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Request.SupplierId).NotEmpty();
        RuleFor(x => x.Request.StoreId).NotEmpty();
        RuleFor(x => x.Request.SupplierInvoiceNumber).MaximumLength(FieldLengths.SupplierInvoiceNumber);
        RuleFor(x => x.Request.Notes).MaximumLength(FieldLengths.PurchaseOrderNotes);
        this.ValidateLines(x => x.Request);

        RuleFor(x => x.Request.PriceUpdates.Count).LessThanOrEqualTo(PurchaseLimits.MaxLinesPerOrder);
        RuleFor(x => x.Request.PriceUpdates)
            .Must(u => u.Select(p => p.VariantId).Distinct().Count() == u.Count)
            .When(x => x.Request.PriceUpdates.Count > 0)
            .WithMessage("The same item has two new selling prices.")
            .WithErrorCode(ErrorCodes.Purchase.DuplicatePriceUpdate);
        RuleForEach(x => x.Request.PriceUpdates).ChildRules(update =>
        {
            update.RuleFor(p => p.VariantId).NotEmpty();
            update.RuleFor(p => p.SellingPrice).GreaterThan(0)
                .WithMessage("A new selling price must be more than zero.")
                .WithErrorCode(ErrorCodes.Purchase.PriceUpdateInvalid)
                .PrecisionScale(DecimalPrecision.AmountDigits, DecimalPrecision.PriceScale, ignoreTrailingZeros: true);
        });
        RuleForEach(x => x.Request.PriceUpdates)
            .Must((x, p) => x.Request.Lines.Any(l => l.VariantId == p.VariantId))
            .WithMessage("A new selling price names an item that isn't on the invoice.")
            .WithErrorCode(ErrorCodes.Purchase.PriceUpdateNotOnInvoice)
            .WithState((_, p) => new Dictionary<string, object?> { ["variantId"] = p.VariantId });

        RuleFor(x => x.Request.SupplierItemCodes.Count).LessThanOrEqualTo(PurchaseLimits.MaxLinesPerOrder);
        RuleForEach(x => x.Request.SupplierItemCodes).ChildRules(code =>
        {
            code.RuleFor(c => c.VariantId).NotEmpty();
            code.RuleFor(c => c.Code).NotEmpty().MaximumLength(FieldLengths.SupplierItemCode);
        });
        RuleForEach(x => x.Request.SupplierItemCodes)
            .Must((x, c) => x.Request.Lines.Any(l => l.VariantId == c.VariantId))
            .WithMessage("A supplier item code names an item that isn't on the invoice.")
            .WithErrorCode(ErrorCodes.Purchase.SupplierCodeNotOnInvoice)
            .WithState((_, c) => new Dictionary<string, object?> { ["variantId"] = c.VariantId });
        RuleForEach(x => x.Request.SupplierItemCodes)
            .Must((x, c) => x.Request.SupplierItemCodes.Count(o => SameCode(o.Code, c.Code)) == 1)
            .When(x => x.Request.SupplierItemCodes.Count > 1)
            .WithMessage("The same supplier item code appears twice on the invoice.")
            .WithErrorCode(ErrorCodes.Purchase.DuplicateSupplierCode)
            .WithState((_, c) => new Dictionary<string, object?> { ["code"] = c.Code?.Trim() });
    }

    /// <summary>Codes compare trimmed and ignoring case, as the unique index does.</summary>
    private static bool SameCode(string? a, string? b) =>
        string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
}
