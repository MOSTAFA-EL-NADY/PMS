using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Returns.GetReturns;

/// <summary>
/// Returns, newest first. <paramref name="Search"/>: "R-12" (return), "#42" (original receipt), or a
/// product name / SKU in any language. <paramref name="From"/>/<paramref name="To"/> are UTC instants.
/// </summary>
[RequiresPermission(Permissions.Returns.Create, Permissions.Sales.ViewAll, Permissions.Finance.ReportsSales)]
public record GetReturnsQuery(Guid? StoreId, DateTime? From, DateTime? To, string? Search, int Page, int PageSize)
    : IRequest<PagedResult<ReturnSummaryDto>>, IPagedQuery;
