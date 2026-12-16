using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Customers.AdjustLoyaltyPoints;

/// <summary>A manual points correction by the signed-in user, with a reason.</summary>
public record AdjustLoyaltyPointsCommand(Guid UserId, Guid CustomerId, AdjustLoyaltyPointsRequest Request) : IRequest<CustomerDto>;
