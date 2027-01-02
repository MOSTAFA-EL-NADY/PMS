using PMS.Application.Common.Subscriptions;
using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.UpdateMyPreferences;

/// <summary>Updates the signed-in user's own preferences (currently just UI language).</summary>
[AnyAuthenticatedUser]
[AllowedWithTemporaryPassword]
[AllowedWithoutSubscription]
public record UpdateMyPreferencesCommand(Guid UserId, UpdatePreferencesRequest Request) : IRequest<bool>;
