using FluentValidation;
using PMS.Admin.Application.Common.Tenants;
using PMS.Application.Common.Pagination;

namespace PMS.Admin.Application.Features.Users.GetTenantUsers;

public sealed class GetTenantUsersQueryValidator : PagedQueryValidator<GetTenantUsersQuery>
{
    public GetTenantUsersQueryValidator() => RuleFor(x => x.Search).MaximumLength(AdminLimits.MaxSearchLength);
}
