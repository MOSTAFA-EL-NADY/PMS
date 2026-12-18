using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.SyncOfflineSales;

/// <summary>Records sales a till took while offline, on behalf of the signed-in user.</summary>
[RequiresPermission(Permissions.Pos.Sell)]
public record SyncOfflineSalesCommand(Guid UserId, SyncOfflineSalesRequest Request) : IRequest<SyncOfflineSalesResultDto>;
