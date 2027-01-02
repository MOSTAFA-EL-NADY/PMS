using PMS.Application.Common.Subscriptions;
using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.ChangeMyPassword;

/// <summary>
/// The signed-in user changes their own password (also the way out of a temporary one). Every other
/// session of theirs ends; the answer carries a new token for this one.
/// </summary>
[AnyAuthenticatedUser]
[AllowedWithTemporaryPassword]
[AllowedWithoutSubscription]
public record ChangeMyPasswordCommand(Guid UserId, ChangePasswordRequest Request) : IRequest<AuthResultDto>;
