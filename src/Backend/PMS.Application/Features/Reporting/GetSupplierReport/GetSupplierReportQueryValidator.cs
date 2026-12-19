using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.Features.Reporting.GetSupplierReport;

public class GetSupplierReportQueryValidator : PagedQueryValidator<GetSupplierReportQuery>
{
    public GetSupplierReportQueryValidator()
    {
        this.AddPeriodRules();
    }
}
