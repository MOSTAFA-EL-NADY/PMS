using FluentValidation;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.Features.Reporting.GetCashierReportTotals;

public class GetCashierReportTotalsQueryValidator : AbstractValidator<GetCashierReportTotalsQuery>
{
    public GetCashierReportTotalsQueryValidator() => this.AddPeriodRules();
}
