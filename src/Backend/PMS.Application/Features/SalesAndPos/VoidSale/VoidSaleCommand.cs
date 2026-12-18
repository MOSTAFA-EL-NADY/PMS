using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.VoidSale;

/// <summary>Voids a completed sale on behalf of the signed-in user.</summary>
[RequiresPermission(Permissions.Sales.Void)]
public record VoidSaleCommand(Guid OrderId, Guid UserId, VoidSaleRequest Request) : IRequest<SalesOrderDto>;
