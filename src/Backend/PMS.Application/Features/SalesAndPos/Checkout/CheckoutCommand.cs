using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.Checkout;

/// <summary>Completes a POS sale for the signed-in cashier.</summary>
[RequiresPermission(Permissions.Pos.Sell)]
public record CheckoutCommand(Guid CashierUserId, CheckoutRequest Request) : IRequest<SalesOrderDto>;
