using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Returns.CreateReturn;

/// <summary>Takes items back against a sale on behalf of the signed-in user.</summary>
public record CreateReturnCommand(Guid UserId, CreateReturnRequest Request) : IRequest<ReturnDto>;
