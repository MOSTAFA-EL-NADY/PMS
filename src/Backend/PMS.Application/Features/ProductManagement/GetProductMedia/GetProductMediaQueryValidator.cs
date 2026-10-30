using FluentValidation;
using PMS.Application.Common.Pagination;

namespace PMS.Application.Features.ProductManagement.GetProductMedia;

public class GetProductMediaQueryValidator : PagedQueryValidator<GetProductMediaQuery>
{
    public GetProductMediaQueryValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
    }
}
