using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Common.Tenants;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Tenants.GetTenantNotes;

/// <summary>The admins' notes on a shop, newest first. The shop never sees them.</summary>
[PlatformAdminOnly]
public sealed record GetTenantNotesQuery(Guid TenantId, int Page = Paging.FirstPage, int PageSize = AdminLimits.DefaultPageSize)
    : IRequest<PagedResult<TenantNoteDto>>, IPagedQuery;
