using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetInventoryValuation;

/// <summary>Items in stock (one store or all) valued at cost and at selling price, most money tied up first.</summary>
public record GetInventoryValuationQuery(Guid? StoreId, int Page, int PageSize)
    : IRequest<PagedResult<InventoryValuationRowDto>>, IPagedQuery;
