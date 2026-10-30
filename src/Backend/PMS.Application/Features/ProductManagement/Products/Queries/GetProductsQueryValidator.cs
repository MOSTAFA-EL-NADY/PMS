using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Domain.Common;

namespace PMS.Application.Features.ProductManagement.Queries;

public class GetProductsQueryValidator : PagedQueryValidator<GetProductsQuery>
{
    public GetProductsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
    }
}
