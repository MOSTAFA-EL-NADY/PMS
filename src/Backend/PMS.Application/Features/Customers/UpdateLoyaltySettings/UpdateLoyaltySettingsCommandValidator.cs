using FluentValidation;
using PMS.Application.Features.Customers.Common;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Customers.UpdateLoyaltySettings;

public class UpdateLoyaltySettingsCommandValidator : AbstractValidator<UpdateLoyaltySettingsCommand>
{
    public UpdateLoyaltySettingsCommandValidator()
    {
        RuleFor(x => x.Request.AmountPerPoint)
            .Must(a => a > 0 && a <= LoyaltyLimits.MaxAmountPerPoint
                && decimal.Round(a, DecimalPrecision.MoneyScale) == a)
            .WithMessage($"Money per point must be above 0, at most {LoyaltyLimits.MaxAmountPerPoint}, with at most {DecimalPrecision.MoneyScale} decimals.")
            .WithErrorCode(ErrorCodes.Loyalty.AmountPerPointInvalid)
            .WithState(_ => new Dictionary<string, object?> { ["max"] = LoyaltyLimits.MaxAmountPerPoint });
        RuleFor(x => x.Request)
            .Must(r => r.SilverThreshold > 0 && r.SilverThreshold < r.GoldThreshold
                && r.GoldThreshold < r.PlatinumThreshold && r.PlatinumThreshold <= LoyaltyLimits.MaxTierThreshold)
            .OverridePropertyName("SilverThreshold")
            .WithMessage("Tier thresholds must rise: 0 < silver < gold < platinum, within the limit.")
            .WithErrorCode(ErrorCodes.Loyalty.ThresholdsOrder)
            .WithState(_ => new Dictionary<string, object?> { ["max"] = LoyaltyLimits.MaxTierThreshold });
    }
}
