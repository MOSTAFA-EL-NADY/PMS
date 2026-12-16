using FluentValidation;
using PMS.Application.Features.Customers.Common;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Customers.AdjustLoyaltyPoints;

public class AdjustLoyaltyPointsCommandValidator : AbstractValidator<AdjustLoyaltyPointsCommand>
{
    public AdjustLoyaltyPointsCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.Request.Points)
            .NotEqual(0)
            .WithMessage("An adjustment of zero points changes nothing.")
            .WithErrorCode(ErrorCodes.Loyalty.AdjustmentZero);
        RuleFor(x => x.Request.Points).InclusiveBetween(-LoyaltyLimits.MaxAdjustmentPoints, LoyaltyLimits.MaxAdjustmentPoints);
        RuleFor(x => x.Request.Note).NotEmpty().MaximumLength(FieldLengths.LoyaltyNote);
    }
}
