using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.GetPurchaseOrderTotals;

/// <summary>Purchase orders per status, over the list's filters (the status filter aside).</summary>
[RequiresPermission(Permissions.Purchasing.Manage)]
public record GetPurchaseOrderTotalsQuery(string? Search, Guid? SupplierId, Guid? StoreId) : IRequest<PurchaseOrderTotalsDto>;
