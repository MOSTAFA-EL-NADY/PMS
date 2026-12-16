using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Pricing.GetPosPromotions;

/// <summary>
/// The promotions a till needs: switched on and not over yet (scheduled ones too, so an offline till
/// starts them on time), ordered by id — the pricing engine's tie-break order, same as the server's.
/// </summary>
public record GetPosPromotionsQuery(int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize)
    : IRequest<PagedResult<PosPromotionDto>>, IPagedQuery;
