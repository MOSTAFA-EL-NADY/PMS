using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetCategorySales;

/// <summary>Net sales and units per category over [From, To), biggest first (returns come off).</summary>
[RequiresPermission(Permissions.Finance.ReportsSales)]
public record GetCategorySalesQuery(DateTime From, DateTime To, Guid? StoreId, int Page, int PageSize)
    : IRequest<PagedResult<CategorySalesDto>>, IReportPeriod, IPagedQuery;
