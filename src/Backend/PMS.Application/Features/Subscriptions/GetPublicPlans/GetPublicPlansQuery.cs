using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Subscriptions.GetPublicPlans;

/// <summary>
/// What the public landing page shows: the public, active plans with their prices, the free trial's
/// length and PMS support's details. Anonymous (a visitor has no account). Nothing private: prices
/// and support details PMS publishes.
/// </summary>
[AllowAnonymousRequest]
public sealed record GetPublicPlansQuery(int Page = Paging.FirstPage, int PageSize = Paging.PublicPlansPageSize)
    : IRequest<PublicPlansDto>, IPagedQuery;
