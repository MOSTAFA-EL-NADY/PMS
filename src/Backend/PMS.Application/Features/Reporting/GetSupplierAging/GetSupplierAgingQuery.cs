using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetSupplierAging;

/// <summary>What each supplier is owed now, by days since the goods arrived. Most owed first.</summary>
[RequiresPermission(Permissions.Finance.ReportsProfit)]
public record GetSupplierAgingQuery(Guid? StoreId, string? TimeZone, int Page, int PageSize)
    : IRequest<PagedResult<SupplierAgingRowDto>>, IPagedQuery;
