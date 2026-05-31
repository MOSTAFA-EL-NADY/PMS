using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.Queries;

public record GetCurrentUserQuery(Guid UserId) : IRequest<UserDto?>;
