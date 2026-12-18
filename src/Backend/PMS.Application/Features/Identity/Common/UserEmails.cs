using Microsoft.EntityFrameworkCore;
using PMS.Domain.Entities;

namespace PMS.Application.Features.Identity.Common;

/// <summary>
/// Emails are unique across every organization, because signing in finds the account by email
/// alone. This is the one place outside login and registration that looks past the tenant filter
/// (allowed by the Semgrep rule), and it only answers yes or no.
/// </summary>
public static class UserEmails
{
    public static string Normalize(string email) => email.Trim().ToLowerInvariant();

    /// <summary>Whether any user of any organization already has <paramref name="normalizedEmail"/>.</summary>
    public static Task<bool> IsTakenAnywhereAsync(this IQueryable<User> users, string normalizedEmail, CancellationToken ct)
        => users.IgnoreQueryFilters().AnyAsync(u => u.Email == normalizedEmail, ct);
}
