using FluentValidation;
using PMS.Domain.Common;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.Common;

/// <summary>One tender of a sale — shared by checkout and offline sync.</summary>
public class PaymentRequestValidator : AbstractValidator<CheckoutPaymentRequest>
{
    public PaymentRequestValidator()
    {
        RuleFor(p => p.Method)
            .Must(code => PaymentMethodCodes.TryParse(code, out _))
            .WithMessage(p => $"Unknown payment method '{p.Method}'.")
            .WithErrorCode(ErrorCodes.Payment.InvalidMethod)
            .WithState(p => new Dictionary<string, object?> { ["method"] = p.Method });
        RuleFor(p => p.Amount).GreaterThan(0);
        RuleFor(p => p.TenderedAmount)
            .Null()
            .When(p => PaymentMethodCodes.TryParse(p.Method, out var m) && m != PaymentMethod.Cash)
            .WithMessage("Only cash payments have a tendered amount.")
            .WithErrorCode(ErrorCodes.Payment.TenderNotCash);
        RuleFor(p => p.TenderedAmount)
            .Must((p, tendered) => MoneyMath.Round(tendered!.Value) >= MoneyMath.Round(p.Amount))
            .When(p => p.TenderedAmount.HasValue && PaymentMethodCodes.TryParse(p.Method, out var m) && m == PaymentMethod.Cash)
            .WithMessage(p => $"Cash tendered {p.TenderedAmount} is less than the cash amount {p.Amount}.")
            .WithErrorCode(ErrorCodes.Payment.TenderTooLow)
            .WithState(p => new Dictionary<string, object?>
            {
                ["amount"] = MoneyMath.Round(p.Amount),
                ["tendered"] = MoneyMath.Round(p.TenderedAmount!.Value)
            });
        RuleFor(p => p.Reference).MaximumLength(FieldLengths.PaymentReference);
        // Points: a whole number above zero, nothing else; other tenders carry no points.
        RuleFor(p => p)
            .Must(p => IsPoints(p) ? p.Points > 0 && p.Reference is null : p.Points is null)
            .OverridePropertyName(nameof(CheckoutPaymentRequest.Points))
            .When(p => PaymentMethodCodes.TryParse(p.Method, out _))
            .WithMessage("A points payment has a number of points above zero; other payments have none.")
            .WithErrorCode(ErrorCodes.Payment.PointsInvalid);
    }

    public static bool IsPoints(CheckoutPaymentRequest p)
        => PaymentMethodCodes.TryParse(p.Method, out var m) && m == PaymentMethod.Points;
}
