using FluentValidation;
using PMS.Admin.Application.Features.Stats.Common;
using PMS.Application.Common.Pagination;

namespace PMS.Admin.Application.Features.Stats.GetTopTenants;

public sealed class GetTopTenantsQueryValidator : PagedQueryValidator<GetTopTenantsQuery>
{
    public GetTopTenantsQueryValidator() => RuleFor(x => x.Days).ValidDays();
}
