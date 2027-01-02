using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Common.Tenants;
using PMS.Admin.Application.Features.Payments.Common;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Payments.GetPayments;

/// <summary>
/// Every shop's subscription payments, a page at a time: by <see cref="Status"/> (a
/// <c>SubscriptionPaymentStatuses</c> code), <see cref="TenantId"/>, <see cref="Method"/>, and
/// <see cref="Search"/> (the reference or the shop's name). Sorted by <c>reportedAt</c>, <c>amount</c>
/// or <c>decidedAt</c> ("-" first for the other way); newest first without one.
/// </summary>
[PlatformAdminOnly]
public sealed record GetPaymentsQuery(
    string? Status = null, Guid? TenantId = null, string? Method = null, string? Search = null, string? Sort = null,
    int Page = Paging.FirstPage, int PageSize = AdminLimits.DefaultPageSize)
    : IRequest<PagedResult<PlatformPaymentDto>>, IPagedQuery, ISortedQuery;
