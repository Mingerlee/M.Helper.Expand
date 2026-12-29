using System.Linq.Expressions;
using System.Text.Json;

namespace M.Simple.EntityFrameworkCore;

/// <summary>动态页面查询条件及排序设置。</summary>
public sealed class DynamicPageQueryModel
{
    /// <summary>筛选条件树；为空时不添加动态筛选。</summary>
    public DynamicFilterGroup? Filter { get; init; }

    /// <summary>排序条件，按列表顺序应用。</summary>
    public List<DynamicPageSort> Sorts { get; init; } = [];
}

/// <summary>动态筛选条件组。</summary>
public sealed class DynamicFilterGroup
{
    /// <summary>组内条件的组合方式。</summary>
    public FilterLogic Logic { get; init; } = FilterLogic.And;

    /// <summary>组内字段条件。</summary>
    public List<DynamicFilterCondition> Conditions { get; init; } = [];

    /// <summary>嵌套条件组。</summary>
    public List<DynamicFilterGroup> Groups { get; init; } = [];
}

/// <summary>动态字段筛选条件。</summary>
public sealed record DynamicFilterCondition(string Field, DynamicPageFilterOperator Operator, JsonElement Value);

/// <summary>动态字段排序条件。</summary>
public sealed record DynamicPageSort(string Field, bool Descending = false);

/// <summary>筛选条件组的组合方式。</summary>
public enum FilterLogic
{
    /// <summary>所有条件都必须满足。</summary>
    And,
    /// <summary>任一条件满足即可。</summary>
    Or
}

/// <summary>动态页面筛选支持的比较运算符。</summary>
public enum DynamicPageFilterOperator
{
    /// <summary>等于。</summary>
    Equal,
    /// <summary>不等于。</summary>
    NotEqual,
    /// <summary>字符串包含指定内容。</summary>
    Contains,
    /// <summary>字符串以指定内容开头。</summary>
    StartsWith,
    /// <summary>字符串以指定内容结尾。</summary>
    EndsWith,
    /// <summary>大于。</summary>
    GreaterThan,
    /// <summary>大于或等于。</summary>
    GreaterThanOrEqual,
    /// <summary>小于。</summary>
    LessThan,
    /// <summary>小于或等于。</summary>
    LessThanOrEqual,
    /// <summary>值在指定列表中。</summary>
    In,
    /// <summary>值不在指定列表中。</summary>
    NotIn,
    /// <summary>值位于指定的闭区间内。</summary>
    Between,
    /// <summary>值为空。</summary>
    IsNull,
    /// <summary>值不为空。</summary>
    IsNotNull
}

/// <summary>动态页面字段定义集合；字段键同时作为筛选和投影白名单。</summary>
public sealed class DynamicPageFields<T>
{
    private readonly Dictionary<string, IDynamicPageField<T>> _fields = new(StringComparer.Ordinal);

    /// <summary>注册使用内置类型转换和比较规则的字段。</summary>
    public DynamicPageFields<T> Add<TValue>(string key, Expression<Func<T, TValue>> selector,
        params DynamicPageFilterOperator[] operators)
        => AddCustom(key, selector, condition => DynamicPageExpression.BuildDefaultPredicate(selector,
            condition, key), operators);

    /// <summary>注册带业务自定义筛选逻辑的字段。</summary>
    public DynamicPageFields<T> AddCustom<TValue>(string key, Expression<Func<T, TValue>> selector,
        Func<DynamicFilterCondition, Expression<Func<T, bool>>> predicateBuilder,
        params DynamicPageFilterOperator[] operators)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentNullException.ThrowIfNull(predicateBuilder);
        ArgumentNullException.ThrowIfNull(operators);
        if (operators.Length == 0) throw new ArgumentException("At least one operator is required.", nameof(operators));
        if (_fields.ContainsKey(key)) throw new ArgumentException($"Field '{key}' is already registered.", nameof(key));
        _fields.Add(key, new DynamicPageField<T, TValue>(key, selector, operators.ToHashSet(), predicateBuilder));
        return this;
    }

    internal IDynamicPageField<T> GetRequired(string key)
        => _fields.TryGetValue(key, out var field)
            ? field
            : throw new ArgumentException($"Field '{key}' is not registered.", nameof(key));

    internal Expression<Func<T, bool>> BuildPredicate(DynamicFilterGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(group.Conditions);
        ArgumentNullException.ThrowIfNull(group.Groups);
        if (!Enum.IsDefined(group.Logic)) throw new ArgumentOutOfRangeException(nameof(group.Logic));
        var predicates = group.Conditions.Select(condition =>
        {
            ArgumentNullException.ThrowIfNull(condition);
            var field = GetRequired(condition.Field);
            if (!field.Operators.Contains(condition.Operator))
                throw new ArgumentException($"Operator '{condition.Operator}' is not allowed for field '{condition.Field}'.");
            return field.BuildPredicate(condition);
        }).Concat(group.Groups.Select(BuildPredicate)).ToArray();

        if (predicates.Length == 0) throw new ArgumentException("A filter group must contain at least one condition.", nameof(group));
        var parameter = Expression.Parameter(typeof(T), "item");
        var body = predicates.Select(predicate => ExpressionParameterReplacer.Replace(predicate.Body,
                predicate.Parameters[0], parameter))
            .Aggregate(group.Logic == FilterLogic.And ? Expression.AndAlso : Expression.OrElse);
        return Expression.Lambda<Func<T, bool>>(body, parameter);
    }

    internal IQueryable<T> ApplySorts(IQueryable<T> source, IReadOnlyList<DynamicPageSort> sorts)
    {
        IOrderedQueryable<T>? ordered = null;
        foreach (var sort in sorts)
        {
            ArgumentNullException.ThrowIfNull(sort);
            var field = GetRequired(sort.Field);
            var selector = field.Selector;
            var methodName = ordered is null
                ? sort.Descending ? nameof(Queryable.OrderByDescending) : nameof(Queryable.OrderBy)
                : sort.Descending ? nameof(Queryable.ThenByDescending) : nameof(Queryable.ThenBy);
            var method = typeof(Queryable).GetMethods().Single(method => method.Name == methodName
                && method.IsGenericMethodDefinition && method.GetGenericArguments().Length == 2
                && method.GetParameters().Length == 2);
            var call = Expression.Call(method.MakeGenericMethod(typeof(T), selector.ReturnType),
                (ordered ?? source).Expression, Expression.Quote(selector));
            ordered = (IOrderedQueryable<T>)source.Provider.CreateQuery<T>(call);
        }
        return ordered ?? source;
    }
}

/// <summary>Builds query rows that expose ordinary and derived fields before filtering and paging.</summary>
public interface IDynamicPageQueryShape<TSource, TRow>
{
    /// <summary>Creates a queryable row shape from the permission-scoped source query.</summary>
    IQueryable<TRow> BuildQuery(IQueryable<TSource> source);

    /// <summary>Defines the selectable, filterable and sortable fields on the shaped rows.</summary>
    DynamicPageFields<TRow> Fields { get; }
}

internal interface IDynamicPageField<T>
{
    string Key { get; }
    LambdaExpression Selector { get; }
    IReadOnlySet<DynamicPageFilterOperator> Operators { get; }
    Expression<Func<T, bool>> BuildPredicate(DynamicFilterCondition condition);
}

internal sealed class DynamicPageField<T, TValue>(string key, Expression<Func<T, TValue>> selector,
    IReadOnlySet<DynamicPageFilterOperator> operators,
    Func<DynamicFilterCondition, Expression<Func<T, bool>>> predicateBuilder) : IDynamicPageField<T>
{
    public string Key => key;
    public LambdaExpression Selector => selector;
    public IReadOnlySet<DynamicPageFilterOperator> Operators => operators;
    public Expression<Func<T, bool>> BuildPredicate(DynamicFilterCondition condition) => predicateBuilder(condition);
}

internal static class DynamicPageExpression
{
    public static Expression<Func<T, bool>> BuildDefaultPredicate<T, TValue>(Expression<Func<T, TValue>> selector,
        DynamicFilterCondition condition, string field)
    {
        var parameter = selector.Parameters[0];
        var member = selector.Body;
        if (condition.Operator is DynamicPageFilterOperator.IsNull or DynamicPageFilterOperator.IsNotNull)
        {
            if (member.Type.IsValueType && Nullable.GetUnderlyingType(member.Type) is null)
                throw new ArgumentException($"Field '{field}' does not support null checks.");
            var isNull = Expression.Equal(member, Expression.Constant(null, member.Type));
            return Expression.Lambda<Func<T, bool>>(condition.Operator == DynamicPageFilterOperator.IsNull
                ? isNull : Expression.Not(isNull), parameter);
        }

        var targetType = Nullable.GetUnderlyingType(typeof(TValue)) ?? typeof(TValue);
        var valueType = Nullable.GetUnderlyingType(member.Type) ?? member.Type;
        var left = member;
        Expression? hasValue = null;
        if (Nullable.GetUnderlyingType(member.Type) is not null)
        {
            hasValue = Expression.Property(member, nameof(Nullable<int>.HasValue));
            left = Expression.Property(member, nameof(Nullable<int>.Value));
        }
        if (targetType != valueType)
            throw new ArgumentException($"The registered selector type for field '{field}' is inconsistent.");

        Expression comparison;
        if (condition.Operator is DynamicPageFilterOperator.In or DynamicPageFilterOperator.NotIn)
        {
            if (condition.Value.ValueKind != JsonValueKind.Array)
                throw new ArgumentException($"Operator '{condition.Operator}' requires an array value.", nameof(condition));
            var values = Array.CreateInstance(targetType, condition.Value.GetArrayLength());
            var index = 0;
            foreach (var item in condition.Value.EnumerateArray())
                values.SetValue(ConvertValue(item, targetType, field), index++);
            var contains = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [targetType],
                Expression.Constant(values), left);
            comparison = condition.Operator == DynamicPageFilterOperator.In ? contains : Expression.Not(contains);
        }
        else if (condition.Operator == DynamicPageFilterOperator.Between)
        {
            if (condition.Value.ValueKind != JsonValueKind.Array || condition.Value.GetArrayLength() != 2)
                throw new ArgumentException("Between requires an array containing exactly two values.", nameof(condition));
            var values = condition.Value.EnumerateArray().ToArray();
            comparison = Expression.AndAlso(
                Expression.GreaterThanOrEqual(left, Expression.Constant(ConvertValue(values[0], targetType, field), targetType)),
                Expression.LessThanOrEqual(left, Expression.Constant(ConvertValue(values[1], targetType, field), targetType)));
        }
        else
        {
            object? converted = condition.Value.ValueKind == JsonValueKind.Null
                ? null : ConvertValue(condition.Value, targetType, field);
            if (converted is null)
            {
                if (condition.Operator is not (DynamicPageFilterOperator.Equal or DynamicPageFilterOperator.NotEqual))
                    throw new ArgumentException($"A null value only supports equality operators for field '{field}'.");
                if (member.Type.IsValueType && Nullable.GetUnderlyingType(member.Type) is null)
                    throw new ArgumentException($"Field '{field}' does not support null values.");
                comparison = Expression.Equal(member, Expression.Constant(null, member.Type));
                if (condition.Operator == DynamicPageFilterOperator.NotEqual) comparison = Expression.Not(comparison);
            }
            else
            {
                var constant = Expression.Constant(converted, targetType);
                comparison = condition.Operator switch
                {
                    DynamicPageFilterOperator.Equal => Expression.Equal(left, constant),
                    DynamicPageFilterOperator.NotEqual => Expression.NotEqual(left, constant),
                    DynamicPageFilterOperator.GreaterThan => Expression.GreaterThan(left, constant),
                    DynamicPageFilterOperator.GreaterThanOrEqual => Expression.GreaterThanOrEqual(left, constant),
                    DynamicPageFilterOperator.LessThan => Expression.LessThan(left, constant),
                    DynamicPageFilterOperator.LessThanOrEqual => Expression.LessThanOrEqual(left, constant),
                    DynamicPageFilterOperator.Contains when targetType == typeof(string) => StringCall(left, nameof(string.Contains), constant),
                    DynamicPageFilterOperator.StartsWith when targetType == typeof(string) => StringCall(left, nameof(string.StartsWith), constant),
                    DynamicPageFilterOperator.EndsWith when targetType == typeof(string) => StringCall(left, nameof(string.EndsWith), constant),
                    _ => throw new ArgumentException($"Operator '{condition.Operator}' is not supported for field '{field}'.")
                };
            }
        }

        if (hasValue is not null && condition.Value.ValueKind != JsonValueKind.Null)
            comparison = Expression.AndAlso(hasValue, comparison);
        return Expression.Lambda<Func<T, bool>>(comparison, parameter);
    }

    private static Expression StringCall(Expression left, string method, Expression value)
        => Expression.Call(left, typeof(string).GetMethod(method, [typeof(string)])!, value);

    private static object ConvertValue(JsonElement value, Type targetType, string field)
    {
        try
        {
            if (targetType.IsEnum)
                return value.ValueKind == JsonValueKind.String
                    ? Enum.Parse(targetType, value.GetString()!, ignoreCase: true)
                    : Enum.ToObject(targetType, value.GetInt32());
            return value.Deserialize(targetType) ?? throw new ArgumentException($"A value is required for field '{field}'.");
        }
        catch (Exception error) when (error is JsonException or FormatException or InvalidOperationException or OverflowException)
        {
            throw new ArgumentException($"The filter value cannot be converted for field '{field}'.", nameof(value), error);
        }
    }
}

internal sealed class ExpressionParameterReplacer(ParameterExpression source, ParameterExpression target) : ExpressionVisitor
{
    protected override Expression VisitParameter(ParameterExpression node)
        => node == source ? target : base.VisitParameter(node);

    public static Expression Replace(Expression expression, ParameterExpression source, ParameterExpression target)
        => new ExpressionParameterReplacer(source, target).Visit(expression)!;
}
