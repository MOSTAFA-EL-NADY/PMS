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
        this.RuleForSort(GetInventoryQueryHandler.Sorts);
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
        // ListFilters.All (or nothing) means no status filter, like the category filter.
        RuleFor(x => x.Status)
            .Must(s => StockStatusCodes.All.Contains(s!))
            .When(x => ListFilters.IsSet(x.Status))
            .WithErrorCode(PMS.SharedKernel.Common.ErrorCodes.Validation.InvalidOption);
        // Leaving the store out means every store; an empty id is a malformed filter, not "all".
        RuleFor(x => x.StoreId)
            .Must(id => id != Guid.Empty)
            .When(x => x.StoreId.HasValue)
            .WithErrorCode(PMS.SharedKernel.Common.ErrorCodes.Validation.Invalid);
    }
}
