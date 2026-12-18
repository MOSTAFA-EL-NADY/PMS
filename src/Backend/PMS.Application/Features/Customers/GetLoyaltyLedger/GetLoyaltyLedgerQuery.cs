using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Customers.GetLoyaltyLedger;

/// <summary>A customer's points history, newest first.</summary>
[RequiresPermission(Permissions.Customers.Manage)]
public record GetLoyaltyLedgerQuery(Guid CustomerId, int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize)
    : IRequest<PagedResult<LoyaltyTransactionDto>>, IPagedQuery;
