using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.CancelPurchaseOrder;

/// <summary>Cancels an order nothing was received against (Draft or Ordered).</summary>
[RequiresPermission(Permissions.Purchasing.Manage)]
public record CancelPurchaseOrderCommand(Guid Id) : IRequest<PurchaseOrderDto>;
