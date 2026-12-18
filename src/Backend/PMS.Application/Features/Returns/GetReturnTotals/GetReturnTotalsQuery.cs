using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Returns.GetReturnTotals;

/// <summary>Count, units and money refunded over the returns matching the list filters.</summary>
[RequiresPermission(Permissions.Returns.Create, Permissions.Sales.ViewAll, Permissions.Finance.ReportsSales)]
public record GetReturnTotalsQuery(Guid? StoreId, DateTime? From, DateTime? To, string? Search) : IRequest<ReturnTotalsDto>;
