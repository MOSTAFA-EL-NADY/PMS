using FluentValidation;
using PMS.Application.Common.Pricing;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.SalesAndPos.UpdatePosSettings;

public class UpdatePosSettingsCommandValidator : AbstractValidator<UpdatePosSettingsCommand>
{
    public UpdatePosSettingsCommandValidator()
    {
        // Below 100: a discount never makes something free, whoever gives it.
        RuleFor(x => x.Request.MaxManualDiscountPercent)
            .Must(v => v > 0 && v < ManualDiscountRequestValidator.MaxPercent
                && decimal.Round(v, DecimalPrecision.RateScale) == v)
            .WithMessage($"The discount limit is above 0 and below {ManualDiscountRequestValidator.MaxPercent}%.")
            .WithErrorCode(ErrorCodes.Discount.LimitInvalid)
            .WithState(_ => new Dictionary<string, object?> { ["max"] = ManualDiscountRequestValidator.MaxPercent });
    }
}
