using FluentValidation;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.Features.Reporting.GetProfitReport;

public class GetProfitReportQueryValidator : AbstractValidator<GetProfitReportQuery>
{
    public GetProfitReportQueryValidator()
    {
        this.AddPeriodRules();
    }
}
