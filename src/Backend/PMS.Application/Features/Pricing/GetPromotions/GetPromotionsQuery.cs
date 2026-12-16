using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Pricing.GetPromotions;

/// <summary>
/// Promotions, soonest-starting last (newest first). <paramref name="Status"/>: a
/// <c>PromotionStatusCodes</c> value or <c>All</c>/null; <paramref name="Search"/> matches the name in any language.
/// </summary>
public record GetPromotionsQuery(string? Search, string? Status, int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize)
    : IRequest<PagedResult<PromotionDto>>, IPagedQuery;
