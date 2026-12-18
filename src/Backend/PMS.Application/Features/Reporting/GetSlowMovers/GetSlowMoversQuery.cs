using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetSlowMovers;

/// <summary>
/// Items in stock that have not sold in the last <paramref name="Days"/> days (in the store, if
/// one is given), most money tied up first.
/// </summary>
[RequiresPermission(Permissions.Finance.ReportsSales)]
public record GetSlowMoversQuery(Guid? StoreId, int Days, int Page, int PageSize)
    : IRequest<PagedResult<SlowMoverDto>>, IPagedQuery;
