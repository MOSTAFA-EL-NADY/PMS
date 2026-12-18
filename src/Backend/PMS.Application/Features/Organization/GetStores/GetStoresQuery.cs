using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.GetStores;

/// <summary>
/// Stores for the current tenant, alphabetical, one page at a time. Defaults to active-only so
/// that store pickers (inventory, transfers, POS) never offer a deactivated store; the
/// management screen passes <c>IncludeInactive: true</c>.
/// </summary>
[AnyAuthenticatedUser]
public record GetStoresQuery(bool IncludeInactive = false, int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize)
    : IRequest<PagedResult<StoreDto>>, IPagedQuery;
