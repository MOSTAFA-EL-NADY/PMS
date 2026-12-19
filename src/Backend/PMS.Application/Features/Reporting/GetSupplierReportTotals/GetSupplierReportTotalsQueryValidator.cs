using FluentValidation;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.Features.Reporting.GetSupplierReportTotals;

public class GetSupplierReportTotalsQueryValidator : AbstractValidator<GetSupplierReportTotalsQuery>
{
    public GetSupplierReportTotalsQueryValidator()
    {
        this.AddPeriodRules();
    }
}
