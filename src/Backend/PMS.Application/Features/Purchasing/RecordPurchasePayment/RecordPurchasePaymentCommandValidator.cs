using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Application.Features.Purchasing.RecordPurchasePayment;

public class RecordPurchasePaymentCommandValidator : AbstractValidator<RecordPurchasePaymentCommand>
{
    public RecordPurchasePaymentCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Request.Amount).GreaterThan(0)
            .PrecisionScale(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale, ignoreTrailingZeros: true);
        RuleFor(x => x.Request.Note).MaximumLength(FieldLengths.PaymentNote);
        // "Not in the future" needs the order's branch and its time zone, so the handler checks it.
    }
}
