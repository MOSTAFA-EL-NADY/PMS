using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.UpdateMyPreferences;

/// <summary>Updates the signed-in user's own preferences (currently just UI language).</summary>
public record UpdateMyPreferencesCommand(Guid UserId, UpdatePreferencesRequest Request) : IRequest<bool>;
