using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Interfaces;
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

    /// <summary>
    /// Saves a new account. The unique index on <c>Users.Email</c> settles two requests for the same
    /// email that both passed <see cref="IsTakenAnywhereAsync"/> at the same moment: the one that
    /// loses gets the coded refusal (<paramref name="errorCode"/>, 400) instead of a 500.
    /// </summary>
    public static async Task SaveNewAccountAsync(this IUnitOfWork uow, IQueryable<User> users,
        string normalizedEmail, string errorCode, CancellationToken ct, params (string Key, object? Value)[] errorParams)
    {
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            uow.DiscardChanges();
            if (await users.IsTakenAnywhereAsync(normalizedEmail, ct))
                throw new BusinessRuleException(errorCode, "An account with this email already exists.", errorParams);
            throw;
        }
    }
}
