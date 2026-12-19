using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.CollectSaleBalance;

/// <summary>Takes the rest of a sale paid in part on behalf of the signed-in user; the sale is then paid in full.</summary>
[RequiresPermission(Permissions.Sales.Collect)]
public record CollectSaleBalanceCommand(Guid OrderId, Guid UserId, CollectBalanceRequest Request) : IRequest<SalesOrderDto>;
