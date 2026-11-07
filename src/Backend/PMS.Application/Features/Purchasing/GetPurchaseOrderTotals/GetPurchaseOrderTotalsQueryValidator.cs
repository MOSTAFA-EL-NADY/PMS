using FluentValidation;
using PMS.Domain.Common;

namespace PMS.Application.Features.Purchasing.GetPurchaseOrderTotals;

public class GetPurchaseOrderTotalsQueryValidator : AbstractValidator<GetPurchaseOrderTotalsQuery>
{
    public GetPurchaseOrderTotalsQueryValidator() => RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
}
