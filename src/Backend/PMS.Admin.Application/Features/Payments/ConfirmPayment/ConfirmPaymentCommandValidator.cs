using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Admin.Application.Features.Payments.ConfirmPayment;

public sealed class ConfirmPaymentCommandValidator : AbstractValidator<ConfirmPaymentCommand>
{
    public ConfirmPaymentCommandValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(FieldLengths.AdminNote);
    }
}
