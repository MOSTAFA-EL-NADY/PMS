using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.Features.Reporting.GetCashierReport;

public class GetCashierReportQueryValidator : PagedQueryValidator<GetCashierReportQuery>
{
    public GetCashierReportQueryValidator() => this.AddPeriodRules();
}
