using FluentValidation;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.Domain.Common;

namespace PMS.Application.Features.SalesAndPos.Commands;

public class CheckoutCommandValidator : AbstractValidator<CheckoutCommand>
{
    public CheckoutCommandValidator()
    {
        RuleFor(x => x.CashierUserId).NotEmpty();
        RuleFor(x => x.Request.StoreId).NotEmpty();

        RuleFor(x => x.Request.Lines).NotEmpty()
            .WithMessage("The cart is empty.")
            .WithErrorCode(ErrorCodes.Sale.EmptyCart);
        RuleForEach(x => x.Request.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.VariantId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0).LessThanOrEqualTo(SaleLimits.MaxLineQuantity);
        });

        RuleFor(x => x.Request.Payments).NotEmpty()
            .WithMessage("At least one payment is required.")
            .WithErrorCode(ErrorCodes.Payment.Required);
        RuleForEach(x => x.Request.Payments).ChildRules(payment =>
        {
            payment.RuleFor(p => p.Method)
                .Must(code => PaymentMethodCodes.TryParse(code, out _))
                .WithMessage(p => $"Unknown payment method '{p.Method}'.")
                .WithErrorCode(ErrorCodes.Payment.InvalidMethod)
                .WithState(p => new Dictionary<string, object?> { ["method"] = p.Method });
            payment.RuleFor(p => p.Amount).GreaterThan(0);
            payment.RuleFor(p => p.TenderedAmount)
                .Null()
                .When(p => PaymentMethodCodes.TryParse(p.Method, out var m) && m != PaymentMethod.Cash)
                .WithMessage("Only cash payments have a tendered amount.")
                .WithErrorCode(ErrorCodes.Payment.TenderNotCash);
            payment.RuleFor(p => p.TenderedAmount)
                .Must((p, tendered) => SaleMath.Round(tendered!.Value) >= SaleMath.Round(p.Amount))
                .When(p => p.TenderedAmount.HasValue && PaymentMethodCodes.TryParse(p.Method, out var m) && m == PaymentMethod.Cash)
                .WithMessage(p => $"Cash tendered {p.TenderedAmount} is less than the cash amount {p.Amount}.")
                .WithErrorCode(ErrorCodes.Payment.TenderTooLow)
                .WithState(p => new Dictionary<string, object?>
                {
                    ["amount"] = SaleMath.Round(p.Amount),
                    ["tendered"] = SaleMath.Round(p.TenderedAmount!.Value)
                });
            payment.RuleFor(p => p.Reference).MaximumLength(FieldLengths.PaymentReference);
        });
    }
}
