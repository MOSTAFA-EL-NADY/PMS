using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.GetLoyaltyLedger;

/// <summary>A customer's points history, newest first.</summary>
public record GetLoyaltyLedgerQuery(Guid CustomerId, int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize)
    : IRequest<PagedResult<LoyaltyTransactionDto>>, IPagedQuery;
