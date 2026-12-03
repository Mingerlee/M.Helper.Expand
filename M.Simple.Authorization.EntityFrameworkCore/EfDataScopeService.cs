using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace M.Simple.Authorization.EntityFrameworkCore;

public interface IDataScopeService
{
    Task<IQueryable<T>> ApplyAsync<T>(IQueryable<T> query, PermissionSubject subject, string resource, string action, CancellationToken cancellationToken = default) where T : class;
    Task AuthorizeResourceAsync<T>(IQueryable<T> query, Expression<Func<T, bool>> target, PermissionSubject subject, string resource, string action, CancellationToken cancellationToken = default) where T : class;
    Task AuthorizeBatchAsync<T, TKey>(IQueryable<T> query, Expression<Func<T, TKey>> key, IReadOnlyCollection<TKey> ids, PermissionSubject subject, string resource, string action, CancellationToken cancellationToken = default) where T : class;
}

public sealed class EfDataScopeService(IPermissionService permissions, IServiceProvider services) : IDataScopeService
{
    public async Task<IQueryable<T>> ApplyAsync<T>(IQueryable<T> query, PermissionSubject subject, string resource, string action, CancellationToken cancellationToken = default) where T : class
    {
        var decision = await permissions.EvaluateAsync(subject, resource, action, cancellationToken);
        if (!decision.Allowed)
            throw new PermissionDeniedException(resource, action, decision.Reason);
        if (!decision.ScopeRequired)
            throw new PermissionConfigurationException($"Data filtering requires ScopeRequired on {resource}/{action}.");
        var registrations = (IEnumerable<ResourceDataScopeMapping<T>>?)services.GetService(typeof(IEnumerable<ResourceDataScopeMapping<T>>));
        var matches = registrations?.Where(x => x.Resource == resource).ToArray() ?? [];
        if (matches.Length != 1)
            throw new PermissionConfigurationException($"Exactly one mapping is required: {resource}/{typeof(T).Name}.");
        var mapping = matches[0].Mapping;
        if (subject.TenantId.Length != 0 && mapping.TenantPredicate == null)
            throw new PermissionConfigurationException($"Tenant mapping is required: {resource}/{typeof(T).Name}.");
        Expression<Func<T, bool>> predicate = decision.Scope.Mode switch
        {
            DataScopeMode.All => _ => true,
            DataScopeMode.None => _ => false,
            DataScopeMode.Restricted => Restricted(mapping, subject, decision.Scope),
            _ => throw new PermissionConfigurationException("Invalid data scope mode.")
        };
        // 强制条件始终与允许范围相交，All 不能绕过租户及业务隔离。
        if (mapping.TenantPredicate != null)
            predicate = PredicateComposition.Combine(predicate, mapping.TenantPredicate(subject), true);
        foreach (var required in mapping.Required)
            predicate = PredicateComposition.Combine(predicate, required(subject), true);
        return query.Where(predicate);
    }

    public async Task AuthorizeResourceAsync<T>(IQueryable<T> query, Expression<Func<T, bool>> target,
        PermissionSubject subject, string resource, string action, CancellationToken cancellationToken = default) where T : class
    {
        var filtered = await ApplyAsync(query, subject, resource, action, cancellationToken);
        if (!await filtered.AnyAsync(target, cancellationToken))
            throw new PermissionDeniedException(resource, action, "RecordNotInScope");
    }

    /// <summary>全部目标必须存在且属于授权范围。检查后写入应使用同一事务，或直接对已过滤查询更新。</summary>
    public async Task AuthorizeBatchAsync<T, TKey>(IQueryable<T> query, Expression<Func<T, TKey>> key,
        IReadOnlyCollection<TKey> ids, PermissionSubject subject, string resource, string action, CancellationToken cancellationToken = default) where T : class
    {
        var filtered = await ApplyAsync(query, subject, resource, action, cancellationToken);
        var distinct = ids.Distinct().ToArray();
        var contains = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), new[] { typeof(TKey) }, Expression.Constant(distinct), key.Body);
        var target = Expression.Lambda<Func<T, bool>>(contains, key.Parameters);
        // 按业务键去重，避免联表重复行影响全量验证。
        var count = await filtered.Where(target).Select(key).Distinct().CountAsync(cancellationToken);
        if (count != distinct.Length)
            throw new PermissionDeniedException(resource, action, "BatchContainsInaccessibleRecords");
    }

    private static Expression<Func<T, bool>> Restricted<T>(DataScopeMapping<T> mapping, PermissionSubject subject, DataScope scope) where T : class
    {
        if (scope.Clauses.Count == 0)
            throw new PermissionConfigurationException("Restricted scope requires clauses.");
        Expression<Func<T, bool>> predicate = _ => false;
        foreach (var clause in scope.Clauses)
            predicate = PredicateComposition.Combine(predicate, mapping.Build(subject, clause), false);
        return predicate;
    }
}
