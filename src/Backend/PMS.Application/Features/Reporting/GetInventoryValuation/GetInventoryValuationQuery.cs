using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetInventoryValuation;

/// <summary>Items in stock (one store or all) valued at cost and at selling price, most money tied up first.</summary>
[RequiresPermission(Permissions.Finance.ReportsProfit)]
public record GetInventoryValuationQuery(Guid? StoreId, int Page, int PageSize)
    : IRequest<PagedResult<InventoryValuationRowDto>>, IPagedQuery;
