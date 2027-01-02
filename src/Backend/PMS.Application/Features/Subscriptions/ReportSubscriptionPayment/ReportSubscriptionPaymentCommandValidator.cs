using FluentValidation;
using PMS.Application.Common.Subscriptions;

namespace PMS.Application.Features.Subscriptions.ReportSubscriptionPayment;

public sealed class ReportSubscriptionPaymentCommandValidator : AbstractValidator<ReportSubscriptionPaymentCommand>
{
    public ReportSubscriptionPaymentCommandValidator()
    {
        RuleFor(x => x.ClientRequestId).NotEmpty();
        this.RulesForPaymentFields(payerRequired: true);
    }
}
