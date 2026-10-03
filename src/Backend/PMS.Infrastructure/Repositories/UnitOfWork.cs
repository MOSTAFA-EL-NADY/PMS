using Microsoft.EntityFrameworkCore;
using PMS.Application.Interfaces;
using PMS.Infrastructure.Persistence;

namespace PMS.Infrastructure.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly ApplicationDbContext _db;

    public UnitOfWork(ApplicationDbContext db) => _db = db;

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => _db.SaveChangesAsync(cancellationToken);

    public async Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default)
    {
        // The InMemory provider (integration tests) has no transactions and throws on Begin.
        if (!_db.Database.IsRelational())
            return await work(cancellationToken);

        // Via the execution strategy so this keeps working if connection retries are enabled later.
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(ct);
            var result = await work(ct);
            await transaction.CommitAsync(ct);
            return result;
        }, cancellationToken);
    }

    public void Dispose() => GC.SuppressFinalize(this);
}
