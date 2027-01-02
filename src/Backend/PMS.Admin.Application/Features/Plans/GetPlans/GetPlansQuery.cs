using PMS.SharedKernel.Common;
using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Common.Tenants;
using PMS.Application.Common.Pagination;

namespace PMS.Admin.Application.Features.Plans.GetPlans;

/// <summary>A plan as the admin sees it, with how many shops are on it.</summary>
public sealed record PlanDto(
    Guid Id, string Code, string NameAr, string NameEn, decimal? PriceMonthly, decimal? PriceYearly, string CurrencyCode,
    bool IsPublic, bool IsActive, int SortOrder, int Shops, decimal? YearlySavingPercent);

/// <summary>Every plan, a page at a time, in their display order.</summary>
[PlatformAdminOnly]
public sealed record GetPlansQuery(int Page = Paging.FirstPage, int PageSize = AdminLimits.DefaultPageSize)
    : IRequest<PagedResult<PlanDto>>, IPagedQuery;
