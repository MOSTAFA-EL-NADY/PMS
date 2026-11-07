using FluentValidation;

namespace PMS.Application.Features.Purchasing.RemovePurchasePayment;

public class RemovePurchasePaymentCommandValidator : AbstractValidator<RemovePurchasePaymentCommand>
{
    public RemovePurchasePaymentCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.PaymentId).NotEmpty();
    }
}
