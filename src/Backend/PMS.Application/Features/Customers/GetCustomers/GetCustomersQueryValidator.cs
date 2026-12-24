using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Customers.Common;
using PMS.Domain.Common;

namespace PMS.Application.Features.Customers.GetCustomers;

public class GetCustomersQueryValidator : PagedQueryValidator<GetCustomersQuery>
{
    public GetCustomersQueryValidator()
    {
        this.RuleForSort(GetCustomersQueryHandler.Sorts);
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
        // Like the other list filters: an unknown tier is ignored rather than rejected.
        RuleFor(x => x.Tier).MaximumLength(FieldLengths.SearchTerm);
    }
}
