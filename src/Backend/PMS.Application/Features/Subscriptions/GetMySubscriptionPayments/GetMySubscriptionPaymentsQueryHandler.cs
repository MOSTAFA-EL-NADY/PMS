using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Subscriptions.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Subscriptions.GetMySubscriptionPayments;

public sealed class GetMySubscriptionPaymentsQueryHandler : IRequestHandler<GetMySubscriptionPaymentsQuery, PagedResult<SubscriptionPaymentDto>>
{
    private readonly IGenericRepository<SubscriptionPayment> _payments;
    private readonly IPaginator _paginator;

    public GetMySubscriptionPaymentsQueryHandler(IGenericRepository<SubscriptionPayment> payments, IPaginator paginator)
    {
        _payments = payments; _paginator = paginator;
    }

    // Tenant-filtered: the signed-in user's own shop.
    public Task<PagedResult<SubscriptionPaymentDto>> Handle(GetMySubscriptionPaymentsQuery request, CancellationToken ct)
        => _paginator.PaginateAsync(
            _payments.Query()
                .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
                .Select(SubscriptionPaymentRows.ToDto),
            request, ct);
}
