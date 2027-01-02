using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Admin.Application.Features.Plans.UpdatePlan;

public sealed class UpdatePlanCommandValidator : AbstractValidator<UpdatePlanCommand>
{
    public UpdatePlanCommandValidator()
    {
        RuleFor(x => x.NameAr).NotEmpty().MaximumLength(FieldLengths.PlanName);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(FieldLengths.PlanName);
        RuleFor(x => x.PriceMonthly!.Value)
            .GreaterThan(0).LessThanOrEqualTo(DecimalPrecision.MaxMoney)
            .PrecisionScale(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale, ignoreTrailingZeros: true)
            .When(x => x.PriceMonthly is not null).WithName("priceMonthly");
        RuleFor(x => x.PriceYearly!.Value)
            .GreaterThan(0).LessThanOrEqualTo(DecimalPrecision.MaxMoney)
            .PrecisionScale(DecimalPrecision.AmountDigits, DecimalPrecision.MoneyScale, ignoreTrailingZeros: true)
            .When(x => x.PriceYearly is not null).WithName("priceYearly");
    }
}
