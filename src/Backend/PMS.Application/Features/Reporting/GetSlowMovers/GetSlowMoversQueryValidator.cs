using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.Features.Reporting.GetSlowMovers;

public class GetSlowMoversQueryValidator : PagedQueryValidator<GetSlowMoversQuery>
{
    public GetSlowMoversQueryValidator()
    {
        RuleFor(x => x.Days).InclusiveBetween(1, ReportLimits.MaxSlowMoverDays);
    }
}
