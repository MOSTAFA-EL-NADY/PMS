using System.Reflection;
using PMS.Application.Common.Security;

namespace PMS.Admin.Application.Common.Security;

/// <summary>Who may send one admin request type, read once from its attributes.</summary>
public sealed class AdminRequestAccess
{
    public bool Anonymous { get; private init; }
    public bool PlatformAdmin { get; private init; }
    /// <summary>The sign-in step the request belongs to, or null.</summary>
    public string? SignInStep { get; private init; }

    /// <summary>True when the request says who may send it (exactly one kind of attribute).</summary>
    public bool IsDeclared => (Anonymous ? 1 : 0) + (PlatformAdmin ? 1 : 0) + (SignInStep is null ? 0 : 1) == 1;

    public static AdminRequestAccess For(Type requestType) => new()
    {
        Anonymous = requestType.GetCustomAttribute<AllowAnonymousRequestAttribute>() is not null,
        PlatformAdmin = requestType.GetCustomAttribute<PlatformAdminOnlyAttribute>() is not null,
        SignInStep = requestType.GetCustomAttribute<AdminSignInStepAttribute>()?.Purpose,
    };
}
