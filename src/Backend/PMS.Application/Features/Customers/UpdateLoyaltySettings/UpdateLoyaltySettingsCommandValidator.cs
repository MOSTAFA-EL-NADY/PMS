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
        RuleFor(x => x.Request.PointValue)
            .Must(v => v > 0 && v <= LoyaltyLimits.MaxPointValue && decimal.Round(v, DecimalPrecision.PriceScale) == v)
            .WithMessage($"A point's value must be above 0, at most {LoyaltyLimits.MaxPointValue}, with at most {DecimalPrecision.PriceScale} decimals.")
            .WithErrorCode(ErrorCodes.Loyalty.PointValueInvalid)
            .WithState(_ => new Dictionary<string, object?> { ["max"] = LoyaltyLimits.MaxPointValue });
        RuleFor(x => x.Request.MinRedeemPoints)
            .InclusiveBetween(1, LoyaltyLimits.MaxMinRedeemPoints)
            .WithMessage($"The fewest points per sale is between 1 and {LoyaltyLimits.MaxMinRedeemPoints}.")
            .WithErrorCode(ErrorCodes.Loyalty.MinRedeemInvalid)
            .WithState(_ => new Dictionary<string, object?> { ["max"] = LoyaltyLimits.MaxMinRedeemPoints });
    }
}
