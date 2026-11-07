using FluentValidation;
using PMS.Application.Features.Purchasing.Common;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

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
        // The user's "today" may already be tomorrow in UTC, so allow the slack.
        RuleFor(x => x.Request.PaidOn)
            .Must(d => d is null || d.Value <= DateOnly.FromDateTime(DateTime.UtcNow).AddDays(PurchaseLimits.PaymentDateSlackDays))
            .WithMessage("The payment date can't be in the future.")
            .WithErrorCode(ErrorCodes.Purchase.PaymentDateInFuture);
    }
}
