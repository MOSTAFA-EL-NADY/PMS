using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Common.Tenants;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Tenants.GetTenants;

/// <summary>
/// Every shop, a page at a time. <see cref="Search"/> matches the shop's name or address name (slug),
/// or the email of any of its users; <see cref="State"/> is a <see cref="TenantStates"/> code and
/// <see cref="Subscription"/> a <c>SubscriptionStates</c> one (judged now, in the database).
/// Sorted by <c>name</c>, <c>createdAt</c> or <c>endsAt</c> ("-" first for the other way); newest first without one.
/// </summary>
[PlatformAdminOnly]
public sealed record GetTenantsQuery(
    string? Search = null, string? State = null, string? Sort = null, string? Subscription = null,
    int Page = Paging.FirstPage, int PageSize = AdminLimits.DefaultPageSize)
    : IRequest<PagedResult<TenantListItemDto>>, IPagedQuery, ISortedQuery;
