namespace PMS.Application.Common.Interfaces;

/// <summary>The signed-in user of the current request, as the token names them.</summary>
public interface ICurrentUser
{
    /// <summary>The user's id, or null for an anonymous request (login, registration).</summary>
    Guid? UserId { get; }
}
