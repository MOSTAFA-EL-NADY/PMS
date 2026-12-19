using PMS.Application.Common.Pricing;
using FluentValidation;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.SalesAndPos.Checkout;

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
            line.RuleFor(l => l.Discount!).SetValidator(new ManualDiscountRequestValidator()).When(l => l.Discount is not null);
        });
        RuleFor(x => x.Request.OrderDiscount!).SetValidator(new ManualDiscountRequestValidator())
            .When(x => x.Request.OrderDiscount is not null);

        RuleFor(x => x.Request.Payments).NotEmpty()
            .WithMessage("At least one payment is required.")
            .WithErrorCode(ErrorCodes.Payment.Required);
        RuleForEach(x => x.Request.Payments).SetValidator(new PaymentRequestValidator());
        RuleFor(x => x.Request.CustomerId).NotNull()
            .When(x => x.Request.Payments.Any(PaymentRequestValidator.IsPoints))
            .WithMessage("Paying with points needs the sale's customer.")
            .WithErrorCode(ErrorCodes.Payment.PointsNeedCustomer);
        RuleFor(x => x.Request.CustomerId).NotNull()
            .When(x => x.Request.PayLater)
            .WithMessage("A sale paid in part needs its customer.")
            .WithErrorCode(ErrorCodes.Payment.PartialNeedsCustomer);
        RuleFor(x => x.Request.Payments)
            .Must(p => p.Count(PaymentRequestValidator.IsPoints) <= 1)
            .WithMessage("Points are spent once per sale.")
            .WithErrorCode(ErrorCodes.Payment.PointsInvalid);
    }
}
