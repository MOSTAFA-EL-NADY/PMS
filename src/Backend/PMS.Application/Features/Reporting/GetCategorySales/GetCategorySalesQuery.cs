using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.Reporting.Common;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Reporting.GetCategorySales;

/// <summary>Net sales and units per category over [From, To), biggest first (returns come off).</summary>
public record GetCategorySalesQuery(DateTime From, DateTime To, Guid? StoreId, int Page, int PageSize)
    : IRequest<PagedResult<CategorySalesDto>>, IReportPeriod, IPagedQuery;
