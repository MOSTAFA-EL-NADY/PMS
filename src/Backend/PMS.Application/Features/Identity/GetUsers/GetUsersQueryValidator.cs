using FluentValidation;
using PMS.Application.Common;
using PMS.Application.Common.Pagination;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Identity.GetUsers;

public class GetUsersQueryValidator : PagedQueryValidator<GetUsersQuery>
{
    public GetUsersQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(FieldLengths.Email);
        RuleFor(x => x.Role)
            .Must(role => RoleCodes.System.Contains(role!))
            .When(x => ListFilters.IsSet(x.Role))
            .WithErrorCode(ErrorCodes.Role.NotFound)
            .WithState(x => new Dictionary<string, object?> { ["role"] = x.Role });
    }
}
