using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Admin.Application.Features.Payments.RejectPayment;

public sealed class RejectPaymentCommandValidator : AbstractValidator<RejectPaymentCommand>
{
    public RejectPaymentCommandValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(FieldLengths.PaymentNote);
    }
}
