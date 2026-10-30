using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.GetSalesOrder;

/// <summary>One sale with lines and payments (receipt / success screen).</summary>
public record GetSalesOrderQuery(Guid Id) : IRequest<SalesOrderDto?>;
