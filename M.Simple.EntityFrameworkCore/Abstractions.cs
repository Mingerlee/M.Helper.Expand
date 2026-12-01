using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace M.Simple.EntityFrameworkCore;

public interface ISimpleUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    /// <summary>Begins a unit-of-work-owned transaction. Existing transactions cannot be nested or adopted.</summary>
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);
    /// <summary>Commits the owned transaction without saving pending changes.</summary>
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);
    /// <summary>Rolls back the owned transaction, then detaches all tracked entities, discarding pending changes. Does not restore object values.</summary>
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
    /// <summary>Requires an owned transaction, saves changes, then commits. On failure the caller must roll back.</summary>
    Task<int> SaveChangesAndCommitAsync(CancellationToken cancellationToken = default);
}
public interface ISimpleBasicRepository<TEntity> where TEntity : class
{
    IQueryable<TEntity> Query(bool tracking = false);
    Task<TEntity?> FindAsync(Expression<Func<TEntity, bool>> predicate, bool tracking = false, CancellationToken cancellationToken = default);
    Task<List<TEntity>> FindListAsync(Expression<Func<TEntity, bool>>? predicate = null, CancellationToken cancellationToken = default);
    Task<bool> AnyAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default);
    Task<int> CountAsync(Expression<Func<TEntity, bool>>? predicate = null, CancellationToken cancellationToken = default);
    void Add(TEntity entity);
    void AddRange(IEnumerable<TEntity> entities);
    /// <summary>Tracks an entity, allowing asynchronous value generation. Requires SaveChangesAsync.</summary>
    Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);
    /// <summary>Tracks entities, allowing asynchronous value generation. Requires SaveChangesAsync.</summary>
    Task AddRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken = default);
    /// <summary>Marks writable scalar properties as modified. Requires SaveChangesAsync.</summary>
    void Update(TEntity entity);
    void UpdateRange(IEnumerable<TEntity> entities);
    /// <summary>Immediately updates matching rows, bypassing tracking and SaveChanges.</summary>
    Task<int> ExecuteUpdateAsync(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<SetPropertyCalls<TEntity>, SetPropertyCalls<TEntity>>> setters, CancellationToken cancellationToken = default);
    /// <summary>Immediately deletes matching rows, bypassing tracking and SaveChanges.</summary>
    Task<int> ExecuteDeleteAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default);
    void UpdateProperties(TEntity entity, params Expression<Func<TEntity, object?>>[] properties);
    void Remove(TEntity entity);
    void RemoveRange(IEnumerable<TEntity> entities);
}
public interface ISimpleDbContext { DbContext Context { get; } }
internal sealed class SimpleDbContext<TContext>(TContext context) : ISimpleDbContext where TContext : DbContext
{ public DbContext Context => context; }
public sealed class SimpleEfCoreOptions
{
    public int MaxPageSize { get; set; } = 200;
}
