using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.ClosePurchaseOrder;

/// <summary>Closes a partially received order whose remaining items will never arrive.</summary>
[RequiresPermission(Permissions.Purchasing.Manage)]
public record ClosePurchaseOrderCommand(Guid Id, string? Reason) : IRequest<PurchaseOrderDto>;
