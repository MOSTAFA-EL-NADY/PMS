using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Reporting.GetInventoryValuationTotals;

/// <summary>What the stock on hand is worth, at cost and at selling price, in one store or all.</summary>
[RequiresPermission(Permissions.Finance.ReportsProfit)]
public record GetInventoryValuationTotalsQuery(Guid? StoreId) : IRequest<InventoryValuationTotalsDto>;
