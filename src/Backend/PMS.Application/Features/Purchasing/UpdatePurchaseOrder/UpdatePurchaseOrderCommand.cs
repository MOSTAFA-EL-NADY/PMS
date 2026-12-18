using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.UpdatePurchaseOrder;

/// <summary>Replaces the header and lines of a draft purchase order.</summary>
[RequiresPermission(Permissions.Purchasing.Manage)]
public record UpdatePurchaseOrderCommand(Guid Id, SavePurchaseOrderRequest Request) : IRequest<PurchaseOrderDto>;
