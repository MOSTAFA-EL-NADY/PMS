using FluentValidation;
using PMS.Domain.Common;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;

namespace PMS.Application.Common.Subscriptions;

/// <summary>What a subscription payment says, as the shop reports it or an admin records it.</summary>
public interface ISubscriptionPaymentFields
{
    string Method { get; }
    string Cycle { get; }
    decimal Amount { get; }
    string Reference { get; }
    string? PayerNumber { get; }
}

public static class SubscriptionPaymentFieldRules
{
    /// <summary>The checks both the shop's report and the admin's record run on the payment itself.</summary>
    public static void RulesForPaymentFields<T>(this AbstractValidator<T> v, bool payerRequired) where T : ISubscriptionPaymentFields
    {
        v.RuleFor(x => x.Method).NotEmpty()
            .Must(m => SubscriptionPaymentMethods.All.Contains(m))
            .WithErrorCode(ErrorCodes.Validation.InvalidOption);
        v.RuleFor(x => x.Cycle).NotEmpty()
            .Must(c => BillingCycles.Paid.Contains(c))
            .WithErrorCode(ErrorCodes.Validation.InvalidOption);
        v.RuleFor(x => x.Amount)
            .GreaterThan(0).LessThanOrEqualTo(DecimalPrecision.MaxMoney)
            .PrecisionScale(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale, ignoreTrailingZeros: true);
        // Required, and something left once spaces and dashes are taken out.
        v.RuleFor(x => x.Reference).NotEmpty().MaximumLength(FieldLengths.PaymentReference)
            .Must(r => SubscriptionPaymentRules.NormalizeReference(r).Length > 0)
            .WithErrorCode(ErrorCodes.Validation.Required);
        if (payerRequired) v.RuleFor(x => x.PayerNumber).NotEmpty();
        v.RuleFor(x => x.PayerNumber).MaximumLength(FieldLengths.Phone);
    }
}
