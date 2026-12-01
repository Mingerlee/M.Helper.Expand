using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;

namespace M.Simple.EntityFrameworkCore;

public sealed class SimpleBasicRepository<TEntity> : ISimpleBasicRepository<TEntity>
    where TEntity : class
{
    private readonly ISimpleDbContext _accessor;
    private readonly IReadOnlyList<IProperty> _keys;
    private DbContext Context => _accessor.Context;

    public SimpleBasicRepository(ISimpleDbContext accessor)
    {
        ArgumentNullException.ThrowIfNull(accessor);
        _accessor = accessor;
        var entityType = Context.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity '{typeof(TEntity)}' is not mapped in the EF model.");
        var primaryKey = entityType.FindPrimaryKey()
            ?? throw new InvalidOperationException($"Entity '{typeof(TEntity)}' has no primary key.");
        _keys = primaryKey.Properties;
    }
    private DbSet<TEntity> Set => Context.Set<TEntity>();
    public IQueryable<TEntity> Query(bool tracking = false) => tracking ? Set : Set.AsNoTracking();
    public Task<TEntity?> FindAsync(Expression<Func<TEntity, bool>> predicate, bool tracking = false, CancellationToken cancellationToken = default)
        => Query(tracking).FirstOrDefaultAsync(predicate, cancellationToken);
    public Task<List<TEntity>> FindListAsync(Expression<Func<TEntity, bool>>? predicate = null, CancellationToken cancellationToken = default)
        => (predicate is null ? Query() : Query().Where(predicate)).ToListAsync(cancellationToken);
    public Task<bool> AnyAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default)
        => Query().AnyAsync(predicate, cancellationToken);
    public Task<int> CountAsync(Expression<Func<TEntity, bool>>? predicate = null, CancellationToken cancellationToken = default)
        => (predicate is null ? Query() : Query().Where(predicate)).CountAsync(cancellationToken);
    public void Add(TEntity entity) => Set.Add(entity);
    public void AddRange(IEnumerable<TEntity> entities) => Set.AddRange(entities);
    public async Task AddAsync(TEntity entity, CancellationToken cancellationToken = default)
        => await Set.AddAsync(entity, cancellationToken).ConfigureAwait(false);
    public Task AddRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken = default)
        => Set.AddRangeAsync(entities, cancellationToken);
    public void Remove(TEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        Set.Remove(Context.Entry(entity).State == EntityState.Detached ? FindTracked(entity) ?? entity : entity);
    }
    public void RemoveRange(IEnumerable<TEntity> entities)
    {
        ArgumentNullException.ThrowIfNull(entities);
        var items = entities.ToArray();
        foreach (var entity in items) Remove(entity);
    }
    private TEntity? FindTracked(TEntity entity)
    {
        var entry = Context.Entry(entity);
        return Set.Local.FirstOrDefault(local => _keys.All(key =>
        {
            var property = Context.Entry(local).Property(key.Name);
            return !property.IsTemporary && key.GetKeyValueComparer().Equals(
                property.CurrentValue, entry.Property(key.Name).CurrentValue);
        }));
    }
    public void Update(TEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var metadata = Context.Entry(entity).Metadata;
        var properties = metadata.GetProperties().Where(p => !p.IsKey() && !p.IsConcurrencyToken
            && p.ValueGenerated == ValueGenerated.Never && p.GetAfterSaveBehavior() == PropertySaveBehavior.Save).ToArray();
        if (properties.Any(p => p.PropertyInfo is null))
            throw new NotSupportedException("Update requires CLR scalar properties; use a tracked query for shadow properties.");
        UpdateProperties(entity, properties.Select(p =>
        {
            var parameter = Expression.Parameter(typeof(TEntity), "entity");
            return Expression.Lambda<Func<TEntity, object?>>(Expression.Convert(Expression.Property(parameter, p.PropertyInfo!), typeof(object)), parameter);
        }).ToArray());
    }
    public void UpdateRange(IEnumerable<TEntity> entities)
    {
        ArgumentNullException.ThrowIfNull(entities);
        foreach (var entity in entities) Update(entity);
    }
    public Task<int> ExecuteUpdateAsync(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<SetPropertyCalls<TEntity>, SetPropertyCalls<TEntity>>> setters, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(setters);
        return Query().Where(predicate).ExecuteUpdateAsync(setters, cancellationToken);
    }
    public Task<int> ExecuteDeleteAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return Query().Where(predicate).ExecuteDeleteAsync(cancellationToken);
    }
    public void UpdateProperties(TEntity entity, params Expression<Func<TEntity, object?>>[] properties)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(properties);
        if (properties.Length == 0) throw new ArgumentException("Specify at least one property.", nameof(properties));
        var entry = Context.Entry(entity);
        if (!entry.IsKeySet) throw new ArgumentException("A persisted entity key is required.", nameof(entity));
        if (entry.State is EntityState.Added or EntityState.Deleted)
            throw new InvalidOperationException("Cannot partially update an added or deleted entity.");
        // Validate every selector before changing the tracking state.
        var names = properties.Select(selector =>
        {
            ArgumentNullException.ThrowIfNull(selector);
            Expression body = selector.Body;
            if (body is UnaryExpression { NodeType: ExpressionType.Convert } conversion) body = conversion.Operand;
            if (body is not MemberExpression { Member: PropertyInfo } member || member.Expression != selector.Parameters[0])
                throw new ArgumentException("Select a direct scalar property.", nameof(properties));
            var property = entry.Metadata.FindProperty(member.Member.Name);
            if (property is null || property.IsKey() || property.IsConcurrencyToken || property.ValueGenerated != ValueGenerated.Never
                || property.GetAfterSaveBehavior() != PropertySaveBehavior.Save)
                throw new ArgumentException("Keys, generated and concurrency properties cannot be updated here.", nameof(properties));
            return property.Name;
        }).Distinct().ToArray();
        var tracked = entry.State == EntityState.Detached ? FindTracked(entity) : null;
        var target = tracked is null ? entry : Context.Entry(tracked);
        if (target.State is EntityState.Added or EntityState.Deleted)
            throw new InvalidOperationException("Cannot partially update an added or deleted entity.");
        if (target.State == EntityState.Detached) target.State = EntityState.Unchanged;
        foreach (var name in names)
        {
            target.Property(name).CurrentValue = entry.Property(name).CurrentValue;
            target.Property(name).IsModified = true;
        }
    }
}
