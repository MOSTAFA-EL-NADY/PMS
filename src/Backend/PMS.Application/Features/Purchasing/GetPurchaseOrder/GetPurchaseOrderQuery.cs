using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.GetPurchaseOrder;

[RequiresPermission(Permissions.Purchasing.Manage)]
public record GetPurchaseOrderQuery(Guid Id) : IRequest<PurchaseOrderDto?>;
