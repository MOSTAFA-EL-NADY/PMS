using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.Queries;

/// <summary>
/// Paged POS grid: sellable variants with stock at one store. <c>Search</c> matches product name,
/// SKU or barcode in any language; <c>Category</c> is the category name (data).
/// </summary>
public record SearchPosItemsQuery(Guid StoreId, string? Search, string? Category, int Page = 1, int PageSize = 60)
    : IRequest<PagedResult<PosItemDto>>, IPagedQuery;
