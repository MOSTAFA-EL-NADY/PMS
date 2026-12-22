using PMS.Domain.Common;
using FluentValidation;
using PMS.Application.Common.Pagination;

namespace PMS.Application.Features.InventoryControl.GetStockableVariants;

public class GetStockableVariantsQueryValidator : PagedQueryValidator<GetStockableVariantsQuery>
{
    public GetStockableVariantsQueryValidator()
    {
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
    }
}
