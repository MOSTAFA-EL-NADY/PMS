using FluentValidation;
using PMS.Application.Common.Pagination;

namespace PMS.Application.Features.SalesAndPos.Queries;

public class GetSalesOrdersQueryValidator : PagedQueryValidator<GetSalesOrdersQuery>
{
    public GetSalesOrdersQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.To).GreaterThan(x => x.From).When(x => x.From.HasValue && x.To.HasValue);
    }
}
