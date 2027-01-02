using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Common.Tenants;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Tenants.GetTenantEvents;

/// <summary>A shop's timeline: what the admins did to it and its users, newest first.</summary>
[PlatformAdminOnly]
public sealed record GetTenantEventsQuery(Guid TenantId, int Page = Paging.FirstPage, int PageSize = AdminLimits.DefaultPageSize)
    : IRequest<PagedResult<TenantEventDto>>, IPagedQuery;
