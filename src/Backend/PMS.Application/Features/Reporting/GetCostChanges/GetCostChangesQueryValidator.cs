using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.Features.Reporting.GetCostChanges;

public class GetCostChangesQueryValidator : PagedQueryValidator<GetCostChangesQuery>
{
    public GetCostChangesQueryValidator() => this.AddPeriodRules();
}
