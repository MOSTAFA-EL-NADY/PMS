using FluentValidation;
using PMS.Application.Common;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Purchasing.Common;
using PMS.Domain.Common;
using PMS.SharedKernel.Common;

namespace PMS.Application.Features.Purchasing.GetPurchaseOrders;

public class GetPurchaseOrdersQueryValidator : PagedQueryValidator<GetPurchaseOrdersQuery>
{
    public GetPurchaseOrdersQueryValidator()
    {
        this.RuleForSort(GetPurchaseOrdersQueryHandler.Sorts);
        RuleFor(x => x.Search).MaximumLength(FieldLengths.SearchTerm);
        RuleFor(x => x.Status)
            .Must(status => PurchaseStatusCodes.TryParse(status, out _))
            .When(x => ListFilters.IsSet(x.Status))
            .WithMessage(x => $"Unknown purchase order status '{x.Status}'.")
            .WithErrorCode(ErrorCodes.Purchase.InvalidStatusFilter)
            .WithState(x => new Dictionary<string, object?> { ["status"] = x.Status });
        RuleFor(x => x.PaymentStatus)
            .Must(status => PurchasePaymentCodes.TryParse(status, out _))
            .When(x => ListFilters.IsSet(x.PaymentStatus))
            .WithMessage(x => $"Unknown payment status '{x.PaymentStatus}'.")
            .WithErrorCode(ErrorCodes.Purchase.InvalidPaymentStatusFilter)
            .WithState(x => new Dictionary<string, object?> { ["paymentStatus"] = x.PaymentStatus });
    }
}
