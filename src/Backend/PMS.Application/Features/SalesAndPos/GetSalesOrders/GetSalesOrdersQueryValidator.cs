using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Domain.Common;

namespace PMS.Application.Features.SalesAndPos.GetSalesOrders;

public class GetSalesOrdersQueryValidator : PagedQueryValidator<GetSalesOrdersQuery>
{
    public GetSalesOrdersQueryValidator()
    {
        this.RuleForSort(GetSalesOrdersQueryHandler.Sorts);
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
        RuleFor(x => x.To).GreaterThan(x => x.From).When(x => x.From.HasValue && x.To.HasValue);
    }
}
