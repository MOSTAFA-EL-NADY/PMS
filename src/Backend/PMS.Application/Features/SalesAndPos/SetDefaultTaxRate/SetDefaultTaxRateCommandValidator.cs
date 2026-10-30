using FluentValidation;
using PMS.Domain.Common;
using PMS.Application.Features.SalesAndPos.Common;

namespace PMS.Application.Features.SalesAndPos.SetDefaultTaxRate;

public class SetDefaultTaxRateCommandValidator : AbstractValidator<SetDefaultTaxRateCommand>
{
    public SetDefaultTaxRateCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(FieldLengths.TaxRateName);
        RuleFor(x => x.Request.RatePercent).InclusiveBetween(0m, SaleLimits.MaxTaxRatePercent);
    }
}
