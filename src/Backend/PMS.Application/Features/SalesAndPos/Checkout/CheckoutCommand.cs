using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.Checkout;

/// <summary>Completes a POS sale for the signed-in cashier.</summary>
public record CheckoutCommand(Guid CashierUserId, CheckoutRequest Request) : IRequest<SalesOrderDto>;
