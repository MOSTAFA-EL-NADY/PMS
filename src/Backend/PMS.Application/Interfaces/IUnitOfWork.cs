namespace PMS.Application.Interfaces;

public interface IUnitOfWork : IDisposable
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Forgets every pending (unsaved) change. Needed after a failed save when the same unit of
    /// work goes on to save other things — e.g. the next sale in an offline sync batch.
    /// </summary>
    void DiscardChanges();

    /// <summary>
    /// Runs <paramref name="work"/> inside an explicit database transaction: committed when it
    /// completes, rolled back if it throws. Required for Sales, Returns and Stock Adjustments.
    /// </summary>
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default);
}
