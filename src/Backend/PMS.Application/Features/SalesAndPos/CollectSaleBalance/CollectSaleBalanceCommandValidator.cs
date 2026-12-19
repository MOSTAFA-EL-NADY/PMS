using FluentValidation;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Common;
using PMS.Domain.Enums;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.SalesAndPos.CollectSaleBalance;

/// <summary>
/// What can be told from the request alone: a known money method (not points), a tendered amount
/// for cash only, a short reference. Whether the cash covers the amount due needs the sale (domain).
/// </summary>
public class CollectSaleBalanceCommandValidator : AbstractValidator<CollectSaleBalanceCommand>
{
    public CollectSaleBalanceCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Request.Method)
            .Must(code => PaymentMethodCodes.TryParse(code, out _))
            .WithMessage(x => $"Unknown payment method '{x.Request.Method}'.")
            .WithErrorCode(ErrorCodes.Payment.InvalidMethod)
            .WithState(x => new Dictionary<string, object?> { ["method"] = x.Request.Method });
        RuleFor(x => x.Request.Method)
            .Must(code => !PaymentMethodCodes.TryParse(code, out var m) || m != PaymentMethod.Points)
            .WithMessage("The rest of a sale is collected in cash, card or wallet.")
            .WithErrorCode(ErrorCodes.Payment.PointsNotCollectMethod);
        RuleFor(x => x.Request.TenderedAmount)
            .Null()
            .When(x => PaymentMethodCodes.TryParse(x.Request.Method, out var m) && m != PaymentMethod.Cash)
            .WithMessage("Only cash payments have a tendered amount.")
            .WithErrorCode(ErrorCodes.Payment.TenderNotCash);
        RuleFor(x => x.Request.TenderedAmount).GreaterThan(0).When(x => x.Request.TenderedAmount.HasValue);
        RuleFor(x => x.Request.Reference).MaximumLength(FieldLengths.PaymentReference);
    }
}
