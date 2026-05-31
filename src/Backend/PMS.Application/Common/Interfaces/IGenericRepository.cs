using System.Linq;

namespace PMS.Application.Common.Interfaces;

/// <summary>
/// Repository abstraction so Application never touches the concrete DbContext.
/// Query() returns a no-tracking IQueryable for read projections.
/// </summary>
public interface IGenericRepository<T> where T : class
{
    IQueryable<T> Query();
    IQueryable<T> QueryTracked();
    Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(T entity, CancellationToken ct = default);
    void Update(T entity);
    void Remove(T entity);
}
