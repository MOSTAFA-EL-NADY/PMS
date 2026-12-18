using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Customers.AdjustLoyaltyPoints;

/// <summary>A manual points correction by the signed-in user, with a reason.</summary>
[RequiresPermission(Permissions.Customers.LoyaltyAdjust)]
public record AdjustLoyaltyPointsCommand(Guid UserId, Guid CustomerId, AdjustLoyaltyPointsRequest Request) : IRequest<CustomerDto>;
