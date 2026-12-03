using System.Linq.Expressions;
using System.Text.Json;

namespace M.Simple.Authorization.EntityFrameworkCore;

/// <summary>业务模型的范围映射。每个模型可注册不同资源的映射，规则保持强类型。</summary>
public sealed class DataScopeMapping<T> where T : class
{
    private readonly Dictionary<string, Func<PermissionSubject, JsonElement, Expression<Func<T, bool>>>> _rules = new(StringComparer.Ordinal);
    private readonly List<Func<PermissionSubject, Expression<Func<T, bool>>>> _required = new();
    internal Func<PermissionSubject, Expression<Func<T, bool>>>? TenantPredicate { get; private set; }
    internal IEnumerable<Func<PermissionSubject, Expression<Func<T, bool>>>> Required => _required;

    public DataScopeMapping<T> Tenant(Expression<Func<T, string>> field)
    {
        TenantPredicate = subject => Equal(field, subject.TenantId);
        return this;
    }

    /// <summary>即使具有 All 权限也必须满足的业务隔离条件。</summary>
    public DataScopeMapping<T> Require(Func<PermissionSubject, Expression<Func<T, bool>>> predicate)
    {
        _required.Add(predicate);
        return this;
    }

    public DataScopeMapping<T> Owner(string rule, Expression<Func<T, string>> field) =>
        Rule(rule, (subject, _) => Equal(field, subject.Id));

    /// <summary>规则参数形如 { "values": ["D1", "D2"] }，空集合不匹配任何数据。</summary>
    public DataScopeMapping<T> Values<TValue>(string rule, Expression<Func<T, TValue>> field) => Rule(rule, (_, parameters) =>
    {
        if (parameters.ValueKind != JsonValueKind.Object || !parameters.TryGetProperty("values", out var valuesJson)
            || valuesJson.ValueKind != JsonValueKind.Array)
            throw new PermissionConfigurationException($"Rule {rule} requires a values array.");
        var values = valuesJson.Deserialize<TValue[]>()!;
        var contains = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), new[] { typeof(TValue) },
            Expression.Constant(values), field.Body);
        return Expression.Lambda<Func<T, bool>>(contains, field.Parameters);
    });

    /// <summary>支持宿主通过 DI 创建映射并捕获当前作用域 DbContext，生成可翻译的关联子查询。</summary>
    public DataScopeMapping<T> Rule(string code, Func<PermissionSubject, JsonElement, Expression<Func<T, bool>>> predicate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentNullException.ThrowIfNull(predicate);
        if (!_rules.TryAdd(code, predicate))
            throw new PermissionConfigurationException($"Duplicate rule: {code}.");
        return this;
    }

    internal Expression<Func<T, bool>> Build(PermissionSubject subject, DataScopeClause clause)
    {
        if (!_rules.TryGetValue(clause.Rule, out var rule))
            throw new PermissionConfigurationException($"Unregistered rule for {typeof(T).Name}: {clause.Rule}.");
        try
        {
            return rule(subject, clause.Parameters) ?? throw new PermissionConfigurationException($"Rule returned no predicate: {clause.Rule}.");
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException && exception is not PermissionConfigurationException)
        {
            throw new PermissionConfigurationException($"Invalid parameters for rule: {clause.Rule}.");
        }
    }

    private static Expression<Func<T, bool>> Equal<TValue>(Expression<Func<T, TValue>> field, TValue value) =>
        Expression.Lambda<Func<T, bool>>(Expression.Equal(field.Body, Expression.Constant(value, typeof(TValue))), field.Parameters);
}

public sealed record ResourceDataScopeMapping<T>(string Resource, DataScopeMapping<T> Mapping) where T : class;

internal static class PredicateComposition
{
    public static Expression<Func<T, bool>> Combine<T>(Expression<Func<T, bool>> left, Expression<Func<T, bool>> right, bool and)
    {
        var body = new ReplaceParameter(right.Parameters[0], left.Parameters[0]).Visit(right.Body)!;
        return Expression.Lambda<Func<T, bool>>(and ? Expression.AndAlso(left.Body, body) : Expression.OrElse(left.Body, body), left.Parameters);
    }

    private sealed class ReplaceParameter(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}
