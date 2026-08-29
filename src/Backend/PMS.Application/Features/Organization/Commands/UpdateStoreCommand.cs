using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.Commands;

public record UpdateStoreCommand(Guid Id, SaveStoreRequest Request) : IRequest<bool>;
