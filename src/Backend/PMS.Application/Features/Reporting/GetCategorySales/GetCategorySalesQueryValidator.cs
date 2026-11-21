using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;

namespace PMS.Application.Features.Reporting.GetCategorySales;

public class GetCategorySalesQueryValidator : PagedQueryValidator<GetCategorySalesQuery>
{
    public GetCategorySalesQueryValidator() => this.AddPeriodRules();
}
