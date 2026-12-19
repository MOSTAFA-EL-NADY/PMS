using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.MarkSaleReviewed;

/// <summary>
/// A manager has looked at an offline sale flagged for review. Needs the same right as voiding:
/// it is the manager's call whether the sale stands.
/// </summary>
[RequiresPermission(Permissions.Sales.Void)]
public record MarkSaleReviewedCommand(Guid OrderId, Guid UserId) : IRequest<SalesOrderDto>;
