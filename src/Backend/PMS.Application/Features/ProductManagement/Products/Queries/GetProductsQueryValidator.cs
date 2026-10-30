using FluentValidation;
using PMS.Application.Common.Pagination;

namespace PMS.Application.Features.ProductManagement.Queries;

public class GetProductsQueryValidator : PagedQueryValidator<GetProductsQuery>
{
    public GetProductsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
    }
}
