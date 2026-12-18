using FluentValidation;
using PMS.Application.Features.Purchasing.Common;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Purchasing.MatchInvoiceImport;

public class MatchInvoiceImportQueryValidator : AbstractValidator<MatchInvoiceImportQuery>
{
    public MatchInvoiceImportQueryValidator()
    {
        RuleFor(x => x.Request.SupplierId).NotEmpty();
        RuleFor(x => x.Request.Rows).NotEmpty();
        RuleFor(x => x.Request.Rows.Count).LessThanOrEqualTo(PurchaseLimits.MaxImportRows)
            .WithMessage($"An import may match at most {PurchaseLimits.MaxImportRows} rows.")
            .WithErrorCode(ErrorCodes.Purchase.ImportTooManyRows)
            .WithState(_ => new Dictionary<string, object?> { ["max"] = PurchaseLimits.MaxImportRows });

        // Only checked within the limit: past it the request is refused as a whole.
        RuleForEach(x => x.Request.Rows)
            .Must(r => ImportMatchCodes.Clean(r.SupplierCode) is not null
                    || ImportMatchCodes.Clean(r.Barcode) is not null
                    || ImportMatchCodes.Clean(r.Sku) is not null)
            .WithMessage("An imported row has no supplier code, barcode or SKU.")
            .WithErrorCode(ErrorCodes.Purchase.ImportRowNoCode)
            .WithState((x, r) => new Dictionary<string, object?> { ["row"] = x.Request.Rows.IndexOf(r) + 1 })
            .When(x => x.Request.Rows.Count <= PurchaseLimits.MaxImportRows);
        RuleForEach(x => x.Request.Rows).ChildRules(row =>
        {
            row.RuleFor(r => r.SupplierCode).MaximumLength(FieldLengths.SupplierItemCode);
            row.RuleFor(r => r.Barcode).MaximumLength(FieldLengths.Barcode);
            row.RuleFor(r => r.Sku).MaximumLength(FieldLengths.Sku);
        }).When(x => x.Request.Rows.Count <= PurchaseLimits.MaxImportRows);
    }
}
