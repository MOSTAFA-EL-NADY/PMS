using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Customers.GetCustomers;

/// <summary>
/// Customers by name. <paramref name="Search"/> matches the name or email (any language) or, when
/// it has digits, the phone number whatever digits it was typed in; <paramref name="Tier"/> is a
/// tier code; <paramref name="IsActive"/> null means both.
/// </summary>
[RequiresPermission(Permissions.Customers.Manage, Permissions.Pos.Sell)]
public record GetCustomersQuery(
    string? Search, string? Tier, bool? IsActive, int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize, string? Sort = null)
    : IRequest<PagedResult<CustomerDto>>, IPagedQuery, ISortedQuery;
