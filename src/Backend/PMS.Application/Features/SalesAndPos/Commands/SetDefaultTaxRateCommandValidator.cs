using FluentValidation;

namespace PMS.Application.Features.SalesAndPos.Commands;

public class SetDefaultTaxRateCommandValidator : AbstractValidator<SetDefaultTaxRateCommand>
{
    public SetDefaultTaxRateCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Request.RatePercent).InclusiveBetween(0m, 100m);
    }
}
