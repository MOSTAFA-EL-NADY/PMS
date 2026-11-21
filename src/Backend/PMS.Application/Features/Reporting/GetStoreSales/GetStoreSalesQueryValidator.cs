using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.Features.Reporting.GetStoreSales;

public class GetStoreSalesQueryValidator : PagedQueryValidator<GetStoreSalesQuery>
{
    public GetStoreSalesQueryValidator() => this.AddPeriodRules();
}
