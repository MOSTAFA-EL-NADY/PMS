using System.Runtime.ExceptionServices;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Interfaces;
using PMS.Domain.Common;

namespace PMS.Application.Common;

/// <summary>
/// Two identical saves arriving at the same moment both pass the handler's "is it free?" check, and
/// the unique index refuses the second one. Without these, that refusal reaches the user as a 500
/// (regression B08, B13). The changes are discarded (the transaction already rolled back) and the
/// handler decides what the second request gets.
/// </summary>
public static class UniqueRaces
{
    /// <summary>
    /// For a request that carries its own client id (a sale, a return, a receipt, a payment): when the
    /// save is refused, <paramref name="existing"/> looks for the row the other request saved under
    /// that id and the second request gets it, as a retry would. Nothing found: the refusal goes on
    /// (409 <c>COMMON.DUPLICATE</c>, or <c>COMMON.CONCURRENCY_CONFLICT</c> for a version clash).
    /// </summary>
    public static async Task<T> OrExistingAsync<T>(this IUnitOfWork uow, Func<Task<T>> work, Func<Task<T?>> existing)
        where T : class
    {
        try
        {
            return await work();
        }
        // A concurrency refusal counts too: the second request can also lose on a row both changed
        // (the order's or the stock's version) rather than on the id itself. So does a business rule
        // the first request's save now trips (its phone number is taken, the order is received):
        // when the row under this id is there, the first request did exactly this one's work.
        catch (Exception ex) when (ex is DbUpdateException or BusinessRuleException or DomainException)
        {
            uow.DiscardChanges();
            if (await existing() is { } found) return found;
            ExceptionDispatchInfo.Throw(ex);
            throw;
        }
    }

    /// <summary>
    /// For a value that must be free (a SKU, a phone number, a name): when the save is refused,
    /// <paramref name="recheck"/> runs the handler's own check again, which now sees the other row and
    /// throws its coded error with the value (<c>PRODUCT.SKU_TAKEN</c>…). If it finds nothing, the
    /// refusal goes on (409 <c>COMMON.DUPLICATE</c>).
    /// </summary>
    public static async Task SaveCheckingAsync(this IUnitOfWork uow, Func<Task> recheck, CancellationToken ct)
    {
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            uow.DiscardChanges();
            await recheck();
            ExceptionDispatchInfo.Throw(ex);
        }
    }
}
