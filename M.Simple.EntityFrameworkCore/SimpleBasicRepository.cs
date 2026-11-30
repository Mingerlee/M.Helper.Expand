using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;

namespace M.Simple.EntityFrameworkCore;

/// <summary>Single-key convenience operations over the common repository.</summary>
public sealed class SimpleBasicRepository<TEntity, TKey> : ISimpleBasicRepository<TEntity, TKey>
    where TEntity : class
{
    private readonly ISimpleBasicRepository<TEntity> _repository;
    private readonly IProperty _key;
    public SimpleBasicRepository(ISimpleDbContext accessor)
    {
        ArgumentNullException.ThrowIfNull(accessor);
        _repository = new SimpleBasicRepository<TEntity>(accessor);
        var entityType = accessor.Context.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity '{typeof(TEntity)}' is not mapped in the EF model.");
        var primaryKey = entityType.FindPrimaryKey()
            ?? throw new InvalidOperationException($"Entity '{typeof(TEntity)}' has no primary key.");
        if (primaryKey.Properties.Count != 1)
            throw new NotSupportedException("Repositories require a single primary key.");
        _key = primaryKey.Properties[0];
        if (_key.ClrType != typeof(TKey))
            throw new InvalidOperationException($"Mapped key '{_key.Name}' has type '{_key.ClrType}', but repository key type is '{typeof(TKey)}'.");
    }
    public Task<TEntity?> GetByKeyAsync(TKey id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var parameter = Expression.Parameter(typeof(TEntity), "entity");
        var key = Expression.Call(typeof(EF), nameof(EF.Property), [typeof(TKey)],
            parameter, Expression.Constant(_key.Name));
        var predicate = Expression.Lambda<Func<TEntity, bool>>(
            Expression.Equal(key, Expression.Constant(id, typeof(TKey))), parameter);
        return Query(tracking).FirstOrDefaultAsync(predicate, cancellationToken);
    }
    public async Task<bool> RemoveByIdAsync(TKey id, CancellationToken cancellationToken = default)
    {
        var entity = await GetByKeyAsync(id, true, cancellationToken);
        if (entity is null) return false;
        Remove(entity);
        return true;
    }

    public IQueryable<TEntity> Query(bool tracking = false)
        => _repository.Query(tracking);

    public Task<TEntity?> FirstOrDefaultAsync(Expression<Func<TEntity, bool>> predicate, bool tracking = false, CancellationToken cancellationToken = default)
        => _repository.FirstOrDefaultAsync(predicate, tracking, cancellationToken);

    public Task<List<TEntity>> ListAsync(Expression<Func<TEntity, bool>>? predicate = null, CancellationToken cancellationToken = default)
        => _repository.ListAsync(predicate, cancellationToken);

    public Task<bool> AnyAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default)
        => _repository.AnyAsync(predicate, cancellationToken);

    public Task<int> CountAsync(Expression<Func<TEntity, bool>>? predicate = null, CancellationToken cancellationToken = default)
        => _repository.CountAsync(predicate, cancellationToken);

    public void Add(TEntity entity)
        => _repository.Add(entity);

    public void AddRange(IEnumerable<TEntity> entities)
        => _repository.AddRange(entities);

    public void Update(TEntity entity)
        => _repository.Update(entity);

    public void UpdateRange(IEnumerable<TEntity> entities)
        => _repository.UpdateRange(entities);

    public Task<int> ExecuteUpdateAsync(Expression<Func<TEntity, bool>> predicate, Expression<Func<SetPropertyCalls<TEntity>, SetPropertyCalls<TEntity>>> setters, CancellationToken cancellationToken = default)
        => _repository.ExecuteUpdateAsync(predicate, setters, cancellationToken);

    public Task<int> ExecuteDeleteAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default)
        => _repository.ExecuteDeleteAsync(predicate, cancellationToken);

    public void UpdateProperties(TEntity entity, params Expression<Func<TEntity, object?>>[] properties)
        => _repository.UpdateProperties(entity, properties);

    public void Remove(TEntity entity)
        => _repository.Remove(entity);

    public void RemoveRange(IEnumerable<TEntity> entities)
        => _repository.RemoveRange(entities);
}
