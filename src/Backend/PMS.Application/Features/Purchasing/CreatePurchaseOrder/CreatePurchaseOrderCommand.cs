using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.CreatePurchaseOrder;

/// <summary>Creates a draft purchase order on behalf of the signed-in user.</summary>
[RequiresPermission(Permissions.Purchasing.Manage)]
public record CreatePurchaseOrderCommand(Guid UserId, SavePurchaseOrderRequest Request) : IRequest<PurchaseOrderDto>;
