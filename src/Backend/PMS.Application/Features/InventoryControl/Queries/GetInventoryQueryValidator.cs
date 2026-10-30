using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.InventoryControl.Common;

namespace PMS.Application.Features.InventoryControl.Queries;

public class GetInventoryQueryValidator : PagedQueryValidator<GetInventoryQuery>
{
    public GetInventoryQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        // "All" (or nothing) means no status filter, like the category filter.
        RuleFor(x => x.Status)
            .Must(s => StockStatusCodes.All.Contains(s!))
            .When(x => !string.IsNullOrWhiteSpace(x.Status) && x.Status != "All")
            .WithErrorCode(PMS.SharedKernel.Common.ErrorCodes.Validation.InvalidOption);
    }
}
