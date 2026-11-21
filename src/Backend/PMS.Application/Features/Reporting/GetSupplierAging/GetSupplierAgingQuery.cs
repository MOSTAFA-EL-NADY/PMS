using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetSupplierAging;

/// <summary>What each supplier is owed now, by days since the goods arrived. Most owed first.</summary>
public record GetSupplierAgingQuery(Guid? StoreId, string? TimeZone, int Page, int PageSize)
    : IRequest<PagedResult<SupplierAgingRowDto>>, IPagedQuery;
