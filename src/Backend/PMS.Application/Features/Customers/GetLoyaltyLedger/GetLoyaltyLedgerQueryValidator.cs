using FluentValidation;
using PMS.Application.Common.Pagination;

namespace PMS.Application.Features.Customers.GetLoyaltyLedger;

public class GetLoyaltyLedgerQueryValidator : PagedQueryValidator<GetLoyaltyLedgerQuery>
{
    public GetLoyaltyLedgerQueryValidator() => RuleFor(x => x.CustomerId).NotEmpty();
}
