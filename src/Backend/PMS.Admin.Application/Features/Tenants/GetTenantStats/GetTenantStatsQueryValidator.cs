using FluentValidation;
using PMS.Admin.Application.Features.Stats.Common;

namespace PMS.Admin.Application.Features.Tenants.GetTenantStats;

public sealed class GetTenantStatsQueryValidator : AbstractValidator<GetTenantStatsQuery>
{
    public GetTenantStatsQueryValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.Days).ValidDays();
    }
}
