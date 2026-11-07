using FluentValidation;
using PMS.Application.Features.Purchasing.Common;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Purchasing.ReceivePurchaseOrder;

public class ReceivePurchaseOrderCommandValidator : AbstractValidator<ReceivePurchaseOrderCommand>
{
    public ReceivePurchaseOrderCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Request.Note).MaximumLength(FieldLengths.ReceiptNote);

        RuleFor(x => x.Request.Lines).NotEmpty()
            .WithMessage("A receipt needs at least one line.")
            .WithErrorCode(ErrorCodes.Purchase.NoLines);
        RuleFor(x => x.Request.Lines.Count).LessThanOrEqualTo(PurchaseLimits.MaxLinesPerOrder);
        RuleFor(x => x.Request.Lines)
            .Must(lines => lines.Select(l => l.LineId).Distinct().Count() == lines.Count)
            .When(x => x.Request.Lines.Count > 0)
            .WithMessage("The same order line appears twice in the receipt.")
            .WithErrorCode(ErrorCodes.Purchase.DuplicateLine);
        RuleForEach(x => x.Request.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.LineId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0).LessThanOrEqualTo(PurchaseLimits.MaxLineQuantity);
            line.RuleFor(l => l.UnitCost).GreaterThanOrEqualTo(0)
                .PrecisionScale(DecimalPrecision.AmountDigits, DecimalPrecision.PriceScale, ignoreTrailingZeros: true);
        });
    }
}
