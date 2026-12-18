using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Returns.CreateReturn;

/// <summary>Takes items back against a sale on behalf of the signed-in user.</summary>
[RequiresPermission(Permissions.Returns.Create)]
public record CreateReturnCommand(Guid UserId, CreateReturnRequest Request) : IRequest<ReturnDto>;
