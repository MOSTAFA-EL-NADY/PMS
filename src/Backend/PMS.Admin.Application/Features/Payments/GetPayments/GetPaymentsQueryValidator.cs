using FluentValidation;
using PMS.Admin.Application.Common.Tenants;
using PMS.Application.Common.Pagination;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Payments.GetPayments;

public sealed class GetPaymentsQueryValidator : PagedQueryValidator<GetPaymentsQuery>
{
    public GetPaymentsQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(AdminLimits.MaxSearchLength);
        RuleFor(x => x.Status)
            .Must(s => SubscriptionPaymentStatuses.All.Contains(s!))
            .When(x => !string.IsNullOrEmpty(x.Status))
            .WithErrorCode(ErrorCodes.Validation.InvalidOption);
        RuleFor(x => x.Method)
            .Must(m => SubscriptionPaymentMethods.All.Contains(m!))
            .When(x => !string.IsNullOrEmpty(x.Method))
            .WithErrorCode(ErrorCodes.Validation.InvalidOption);
        this.RuleForSort(GetPaymentsQueryHandler.Sorts);
    }
}
