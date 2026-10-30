using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.CreateStore;

public record CreateStoreCommand(SaveStoreRequest Request) : IRequest<Guid>;
