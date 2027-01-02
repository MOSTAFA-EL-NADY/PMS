using FluentValidation;
using PMS.Application.Common.Subscriptions;
using PMS.Domain.Common;

namespace PMS.Admin.Application.Features.Payments.RecordPayment;

public sealed class RecordPaymentCommandValidator : AbstractValidator<RecordPaymentCommand>
{
    public RecordPaymentCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        this.RulesForPaymentFields(payerRequired: false);
        RuleFor(x => x.Note).MaximumLength(FieldLengths.AdminNote);
    }
}
