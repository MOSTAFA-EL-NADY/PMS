using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Common.Subscriptions;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Subscriptions.GetMySubscriptionPayments;

/// <summary>The payments the shop sent PMS, newest first. Paying is the owner's: <c>settings.manage</c>. Runs once the subscription has expired.</summary>
[RequiresPermission(Permissions.Admin.SettingsManage)]
[AllowedWithoutSubscription]
public sealed record GetMySubscriptionPaymentsQuery(int Page = Paging.FirstPage, int PageSize = Paging.SubscriptionPaymentsPageSize)
    : IRequest<PagedResult<SubscriptionPaymentDto>>, IPagedQuery;
