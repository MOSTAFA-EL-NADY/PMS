using MediatR;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Features.Payments.Common;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Payments.GetPayments;

public sealed class GetPaymentsQueryHandler : IRequestHandler<GetPaymentsQuery, PagedResult<PlatformPaymentDto>>
{
    internal static readonly SortKeys<SubscriptionPayment> Sorts = new SortKeys<SubscriptionPayment>()
        .Add("reportedAt", p => p.CreatedAt)
        .Add("amount", p => p.Amount)
        .Add("decidedAt", p => p.DecidedAt);

    private readonly IGenericRepository<SubscriptionPayment> _payments;
    private readonly IPaginator _paginator;

    public GetPaymentsQueryHandler(IGenericRepository<SubscriptionPayment> payments, IPaginator paginator)
    {
        _payments = payments; _paginator = paginator;
    }

    public Task<PagedResult<PlatformPaymentDto>> Handle(GetPaymentsQuery request, CancellationToken ct)
    {
        var payments = _payments.Query().AcrossTenants();
        if (!string.IsNullOrEmpty(request.Status)) payments = payments.Where(p => p.Status == request.Status);
        if (request.TenantId is { } tenantId) payments = payments.Where(p => p.TenantID == tenantId);
        if (!string.IsNullOrEmpty(request.Method)) payments = payments.Where(p => p.Method == request.Method);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var reference = SubscriptionPaymentRules.NormalizeReference(request.Search);
            var term = request.Search.Trim().ToLower();
            payments = payments.Where(p => (reference.Length > 0 && p.Reference.Contains(reference))
                                           || p.Tenant!.Name.ToLower().Contains(term));
        }

        // Newest first unless a column was chosen; the id decides between equal rows.
        var ordered = (Sorts.Order(payments, request.Sort) ?? payments.OrderByDescending(p => p.CreatedAt)).ThenByDescending(p => p.Id);
        return _paginator.PaginateAsync(ordered.Select(PaymentRows.ToDto), request, ct);
    }
}
