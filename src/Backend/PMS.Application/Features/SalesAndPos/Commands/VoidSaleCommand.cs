using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.Commands;

/// <summary>Voids a completed sale on behalf of the signed-in user.</summary>
public record VoidSaleCommand(Guid OrderId, Guid UserId, VoidSaleRequest Request) : IRequest<SalesOrderDto>;
