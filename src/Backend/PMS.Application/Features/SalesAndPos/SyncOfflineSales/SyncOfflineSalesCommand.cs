using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.SyncOfflineSales;

/// <summary>Records sales a till took while offline, on behalf of the signed-in user.</summary>
public record SyncOfflineSalesCommand(Guid UserId, SyncOfflineSalesRequest Request) : IRequest<SyncOfflineSalesResultDto>;
