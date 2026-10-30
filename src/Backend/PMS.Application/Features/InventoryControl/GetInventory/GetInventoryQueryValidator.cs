using FluentValidation;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.InventoryControl.Common;
using PMS.Domain.Common;
using PMS.Application.Common;

namespace PMS.Application.Features.InventoryControl.GetInventory;

public class GetInventoryQueryValidator : PagedQueryValidator<GetInventoryQuery>
{
    public GetInventoryQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
        // ListFilters.All (or nothing) means no status filter, like the category filter.
        RuleFor(x => x.Status)
            .Must(s => StockStatusCodes.All.Contains(s!))
            .When(x => ListFilters.IsSet(x.Status))
            .WithErrorCode(PMS.SharedKernel.Common.ErrorCodes.Validation.InvalidOption);
    }
}
