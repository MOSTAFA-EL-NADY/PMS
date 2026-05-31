using PMS.Application.Interfaces;
using PMS.Infrastructure.Persistence;

namespace PMS.Infrastructure.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly ApplicationDbContext _db;

    public UnitOfWork(ApplicationDbContext db) => _db = db;

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => _db.SaveChangesAsync(cancellationToken);

    public void Dispose() => GC.SuppressFinalize(this);
}
