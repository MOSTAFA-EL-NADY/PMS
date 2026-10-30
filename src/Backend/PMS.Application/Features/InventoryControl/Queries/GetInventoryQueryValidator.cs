using FluentValidation;
using PMS.Application.Common.Pagination;

namespace PMS.Application.Features.InventoryControl.Queries;

public class GetInventoryQueryValidator : PagedQueryValidator<GetInventoryQuery>
{
    public GetInventoryQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
    }
}
