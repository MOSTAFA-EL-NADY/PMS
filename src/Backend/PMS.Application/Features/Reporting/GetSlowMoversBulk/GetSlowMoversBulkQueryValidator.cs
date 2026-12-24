using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.Features.Reporting.GetSlowMoversBulk;

public class GetSlowMoversBulkQueryValidator : CursorQueryValidator<GetSlowMoversBulkQuery>
{
    public GetSlowMoversBulkQueryValidator() : base(Paging.MaxStockExportSize)
    {
        RuleFor(x => x.Days).InclusiveBetween(1, ReportLimits.MaxSlowMoverDays);
    }
}
