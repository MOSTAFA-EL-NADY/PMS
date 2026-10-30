using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.GetCurrentUser;

public record GetCurrentUserQuery(Guid UserId) : IRequest<UserDto?>;
