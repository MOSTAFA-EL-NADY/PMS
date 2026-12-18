using System.Reflection;

namespace PMS.Application.Common.Security;

/// <summary>Who may send one request type, read once from its access attributes.</summary>
public sealed class RequestAccess
{
    public bool Anonymous { get; private init; }
    public bool AnyAuthenticatedUser { get; private init; }
    /// <summary>Every entry must be met; an entry is met by any one of its keys.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Requirements { get; private init; } = [];

    /// <summary>True when the request says who may send it (exactly one kind of attribute).</summary>
    public bool IsDeclared => (Anonymous ? 1 : 0) + (AnyAuthenticatedUser ? 1 : 0) + (Requirements.Count > 0 ? 1 : 0) == 1;

    public static RequestAccess For(Type requestType) => new()
    {
        Anonymous = requestType.GetCustomAttribute<AllowAnonymousRequestAttribute>() is not null,
        AnyAuthenticatedUser = requestType.GetCustomAttribute<AnyAuthenticatedUserAttribute>() is not null,
        Requirements = requestType.GetCustomAttributes<RequiresPermissionAttribute>().Select(a => a.AnyOf).ToList(),
    };

    /// <summary>Whether a user holding <paramref name="granted"/> may send the request.</summary>
    public bool Allows(IReadOnlySet<string> granted)
        => IsDeclared && (Anonymous || AnyAuthenticatedUser || Requirements.All(any => any.Any(granted.Contains)));

    /// <summary>The first requirement <paramref name="granted"/> doesn't meet, for the error's params.</summary>
    public IReadOnlyList<string>? FirstUnmet(IReadOnlySet<string> granted)
        => Requirements.FirstOrDefault(any => !any.Any(granted.Contains));
}
