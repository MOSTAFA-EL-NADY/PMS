using FluentValidation;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Reporting.GetSalesTrend;

public class GetSalesTrendQueryValidator : AbstractValidator<GetSalesTrendQuery>
{
    public GetSalesTrendQueryValidator()
    {
        this.AddPeriodRules();
        RuleFor(x => x.TimeZone)
            .Must(ReportPeriodRules.IsKnownTimeZone)
            .When(x => !string.IsNullOrWhiteSpace(x.TimeZone))
            .WithMessage(x => $"Unknown time zone '{x.TimeZone}'.")
            .WithErrorCode(ErrorCodes.Report.InvalidTimeZone)
            .WithState(x => new Dictionary<string, object?> { ["timeZone"] = x.TimeZone });
    }
}
