using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetCostChanges;

/// <summary>
/// Deliveries in [From, To) whose unit cost differs from the previous delivery of the same item
/// (from any supplier). Biggest relative change first.
/// </summary>
public record GetCostChangesQuery(DateTime From, DateTime To, Guid? StoreId, int Page, int PageSize)
    : IRequest<PagedResult<CostChangeDto>>, IReportPeriod, IPagedQuery;
