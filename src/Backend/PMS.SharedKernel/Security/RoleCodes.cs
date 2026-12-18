namespace PMS.SharedKernel.Security;

/// <summary>
/// Stable codes of the system roles every tenant gets. The API sends the code, never a display
/// name; the frontend translates it under <c>roles.*</c>.
/// </summary>
public static class RoleCodes
{
    /// <summary>The owner: every permission.</summary>
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Cashier = "Cashier";

    public static readonly IReadOnlyList<string> System = [Admin, Manager, Cashier];
}
