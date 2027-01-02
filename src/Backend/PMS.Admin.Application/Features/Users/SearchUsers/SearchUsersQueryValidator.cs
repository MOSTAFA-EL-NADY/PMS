using FluentValidation;
using PMS.Admin.Application.Common.Tenants;
using PMS.Application.Common.Pagination;

namespace PMS.Admin.Application.Features.Users.SearchUsers;

public sealed class SearchUsersQueryValidator : PagedQueryValidator<SearchUsersQuery>
{
    public SearchUsersQueryValidator()
        => RuleFor(x => x.Email).NotEmpty()
            .Must(e => e.Trim().Length >= AdminLimits.MinUserSearchLength)
                .WithErrorCode(PMS.SharedKernel.Common.ErrorCodes.Validation.MinLength)
                .WithState(_ => new Dictionary<string, object?> { ["minLength"] = AdminLimits.MinUserSearchLength })
            .MaximumLength(AdminLimits.MaxSearchLength);
}
