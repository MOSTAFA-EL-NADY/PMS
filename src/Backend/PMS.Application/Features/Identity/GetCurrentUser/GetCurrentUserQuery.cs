using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.GetCurrentUser;

[AnyAuthenticatedUser]
[AllowedWithTemporaryPassword]
public record GetCurrentUserQuery(Guid UserId) : IRequest<UserDto?>;
