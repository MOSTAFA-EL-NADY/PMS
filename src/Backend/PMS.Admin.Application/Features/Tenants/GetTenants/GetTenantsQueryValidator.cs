using FluentValidation;
using PMS.Admin.Application.Common.Tenants;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Tenants.GetTenants;

public sealed class GetTenantsQueryValidator : PagedQueryValidator<GetTenantsQuery>
{
    public GetTenantsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(AdminLimits.MaxSearchLength);
        RuleFor(x => x.State)
            .Must(s => TenantStates.All.Contains(s!))
            .When(x => !string.IsNullOrEmpty(x.State))
            .WithErrorCode(ErrorCodes.Validation.InvalidOption);
        this.RuleForSort(GetTenantsQueryHandler.Sorts);
    }
}
