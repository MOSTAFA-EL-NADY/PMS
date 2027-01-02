using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Stats.Common;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Stats.GetTopTenants;

/// <summary>The shops that sold the most (by number of sales, voided ones left out) in the last <see cref="Days"/> days, a page at a time.</summary>
[PlatformAdminOnly]
public sealed record GetTopTenantsQuery(int Days = StatsRules.DefaultDays, int Page = Paging.FirstPage, int PageSize = StatsRules.TopTenantsPageSize)
    : IRequest<PagedResult<TopTenantDto>>, IPagedQuery;

/// <summary>A busy shop: its sales in its own currency.</summary>
public sealed record TopTenantDto(Guid TenantId, string Name, string State, int Orders, decimal Amount, string CurrencyCode);
