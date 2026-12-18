using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.SubmitPurchaseOrder;

/// <summary>Sends a draft to the supplier (Draft → Ordered); its lines are locked from then on.</summary>
[RequiresPermission(Permissions.Purchasing.Manage)]
public record SubmitPurchaseOrderCommand(Guid Id) : IRequest<PurchaseOrderDto>;
