using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetStoreSales;

/// <summary>
/// Sales per store over [From, To), biggest first. A store appears once it sold or took
/// something back in the period. <see cref="StoreId"/> narrows it to one store.
/// </summary>
[RequiresPermission(Permissions.Finance.ReportsSales)]
public record GetStoreSalesQuery(DateTime From, DateTime To, Guid? StoreId, int Page, int PageSize)
    : IRequest<PagedResult<StoreSalesDto>>, IReportPeriod, IPagedQuery;
