using PMS.Api.Extensions;
using PMS.Application.Common.Interfaces;

namespace PMS.Api.Services;

/// <summary>The signed-in user from the JWT (NameIdentifier claim); null for anonymous requests.</summary>
public class HttpCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public HttpCurrentUser(IHttpContextAccessor accessor) => _accessor = accessor;

    public Guid? UserId => _accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user.GetUserId() : null;
}
