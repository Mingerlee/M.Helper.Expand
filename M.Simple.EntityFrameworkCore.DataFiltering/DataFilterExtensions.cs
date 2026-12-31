using System.Linq.Expressions;
using System.Text.Json;

namespace M.Simple.EntityFrameworkCore.DataFiltering;

public interface IDataFilterScopeProvider
{
    Task<DataFilterScope> GetScopeAsync(DataFilterContext context, CancellationToken cancellationToken = default);
}

public interface IDataFilterValueSource
{
    Task<IReadOnlyCollection<object?>> GetValuesAsync(DataFilterContext context, string source, CancellationToken cancellationToken = default);
}

public static class DataFilterExtensions
{
    public static IQueryable<T> WhereDataScope<T>(this IQueryable<T> query, DataFilterScope scope, DataFilterMapping<T> mapping)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(mapping);
        if (scope.Mode != DataFilterScopeMode.Restricted && scope.Rule is not null)
            throw new InvalidOperationException("Only a Restricted scope can contain a rule.");
        var parameter = Expression.Parameter(typeof(T), "item");
        Expression body = scope.Mode switch
        {
            DataFilterScopeMode.All => Expression.Constant(true),
            DataFilterScopeMode.None => Expression.Constant(false),
            DataFilterScopeMode.Restricted when scope.Rule is not null => Build(scope.Rule, mapping, parameter),
            DataFilterScopeMode.Restricted => throw new InvalidOperationException("Restricted scope requires a rule."),
            _ => throw new InvalidOperationException("Unknown data filter scope mode.")
        };
        foreach (var required in mapping.Required)
            body = Expression.AndAlso(body, ExpressionTools.Replace(required, parameter));
        return query.Where(Expression.Lambda<Func<T, bool>>(body, parameter));
    }

    public static async Task<IQueryable<T>> WhereDataScopeAsync<T>(this IQueryable<T> query, IDataFilterScopeProvider provider,
        DataFilterContext context, DataFilterMapping<T> mapping, CancellationToken cancellationToken = default) where T : class
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(mapping);
        cancellationToken.ThrowIfCancellationRequested();
        var scope = await provider.GetScopeAsync(context, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The data filter scope provider returned no scope.");
        return query.WhereDataScope(scope, mapping);
    }

    private static Expression Build<T>(DataFilterNode node, DataFilterMapping<T> mapping, ParameterExpression parameter) where T : class => node switch
    {
        DataFilterCondition condition => BuildCondition(condition, mapping.Get(condition.Field), parameter),
        DataFilterGroup { Operator: DataFilterGroupOperator.And } group => Combine(group, mapping, parameter, true),
        DataFilterGroup { Operator: DataFilterGroupOperator.Or } group => Combine(group, mapping, parameter, false),
        DataFilterGroup group => throw new InvalidOperationException($"Unsupported group operator '{group.Operator}'."),
        _ => throw new InvalidOperationException("Unknown data filter node.")
    };

    private static Expression BuildCondition(DataFilterCondition condition, FieldMapping mapping, ParameterExpression parameter)
    {
        ArgumentNullException.ThrowIfNull(condition.Values);
        if (!Enum.IsDefined(condition.Operator)) throw new InvalidOperationException("Unknown filter operator.");
        if (condition.Query is not null && (condition.Values.Count != 0 || condition.Operator is not (DataFilterOperator.In or DataFilterOperator.Overlaps)))
            throw new InvalidOperationException("Query sources are supported only by In and Overlaps, without literal values.");
        var field = ExpressionTools.Replace(mapping.Selector, parameter);
        if (mapping.Collection) return BuildCollection(condition, mapping, field);
        if (condition.Operator is DataFilterOperator.Overlaps or DataFilterOperator.CoveredBy or DataFilterOperator.ContainsAll)
            throw new InvalidOperationException($"Operator '{condition.Operator}' requires a collection field.");

        if (condition.Operator == DataFilterOperator.IsNull)
        {
            if (condition.Values.Count != 0) throw new InvalidOperationException("IsNull accepts no values.");
            if (!ExpressionTools.IsNullable(field.Type)) return Expression.Constant(false);
            return ExpressionTools.Guard(field, Expression.Equal(field, Expression.Constant(null, field.Type)), false);
        }

        if (condition.Operator == DataFilterOperator.In)
        {
            var values = condition.Query is null
                ? Values(condition.Values, field.Type)
                : QueryValues(condition.Query, field.Type);
            var contains = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [field.Type], values, field);
            return ExpressionTools.Guard(field, contains, false);
        }

        var converted = condition.Values.Select(value => ConvertValue(value, field.Type)).ToArray();
        Expression result = condition.Operator switch
        {
            DataFilterOperator.Equal when converted.Length == 1 => Expression.Equal(field, Constant(converted[0], field.Type)),
            DataFilterOperator.GreaterThan when converted.Length == 1 => Expression.GreaterThan(field, Constant(converted[0], field.Type)),
            DataFilterOperator.GreaterThanOrEqual when converted.Length == 1 => Expression.GreaterThanOrEqual(field, Constant(converted[0], field.Type)),
            DataFilterOperator.LessThan when converted.Length == 1 => Expression.LessThan(field, Constant(converted[0], field.Type)),
            DataFilterOperator.LessThanOrEqual when converted.Length == 1 => Expression.LessThanOrEqual(field, Constant(converted[0], field.Type)),
            DataFilterOperator.Between when converted.Length == 2 => Expression.AndAlso(
                Expression.GreaterThanOrEqual(field, Constant(converted[0], field.Type)),
                Expression.LessThanOrEqual(field, Constant(converted[1], field.Type))),
            _ => throw new InvalidOperationException($"Operator '{condition.Operator}' has invalid values or is unsupported for scalar fields.")
        };
        return ExpressionTools.Guard(field, result, false);
    }

    private static Expression BuildCollection(DataFilterCondition condition, FieldMapping mapping, Expression collection)
    {
        var elementType = ExpressionTools.ElementType(collection.Type);
        var sourceValues = condition.Query is null ? null : QueryValues(condition.Query, mapping.Element?.ReturnType ?? elementType);
        var valueType = mapping.Element?.ReturnType ?? elementType;
        var values = condition.Query is null ? Values(condition.Values, valueType) : sourceValues!;
        var item = Expression.Parameter(elementType, "itemValue");
        var selected = mapping.Element is null ? item : ExpressionTools.Replace(mapping.Element, item);
        if (selected.Type != valueType) throw new InvalidOperationException("Collection value selector type mismatch.");
        var value = Expression.Parameter(valueType, "allowedValue");
        Expression Match(Expression candidate) => Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [valueType], values, candidate);
        Expression AnyCollection(Expression predicate) => Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), [elementType], collection,
            Expression.Lambda(predicate, item));
        Expression SafeElement(Expression predicate) => mapping.Element is null ? predicate
            : ExpressionTools.IsNullable(item.Type)
                ? Expression.AndAlso(ExpressionTools.NotNull(item), ExpressionTools.Guard(selected, predicate, false))
                : ExpressionTools.Guard(selected, predicate, false);
        Expression IsMatch(Expression candidate) => SafeElement(Expression.Equal(selected, candidate));
        var nonEmpty = AnyCollection(Expression.Constant(true));

        Expression body;
        switch (condition.Operator)
        {
            case DataFilterOperator.Overlaps:
                body = condition.Query is null
                    ? AnyCollection(SafeElement(Match(selected)))
                    : Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), [valueType], values,
                        Expression.Lambda(AnyCollection(IsMatch(value)), value));
                break;
            case DataFilterOperator.CoveredBy:
                body = Expression.AndAlso(nonEmpty, Expression.Not(AnyCollection(Expression.Not(SafeElement(Match(selected))))));
                break;
            case DataFilterOperator.ContainsAll:
                body = Expression.AndAlso(nonEmpty, Expression.Not(Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), [valueType], values,
                    Expression.Lambda(Expression.Not(AnyCollection(IsMatch(value))), value))));
                break;
            default: throw new InvalidOperationException($"Operator '{condition.Operator}' is not valid for a collection field.");
        }
        if (condition.Query is null && condition.Values.Count == 0) body = Expression.Constant(false);
        return ExpressionTools.Guard(collection, body, true);
    }

    private static Expression Combine<T>(DataFilterGroup group, DataFilterMapping<T> mapping, ParameterExpression parameter, bool and) where T : class
    {
        if (group.Children.Count == 0) throw new InvalidOperationException("A filter group cannot be empty.");
        var result = Build(group.Children[0], mapping, parameter);
        for (var i = 1; i < group.Children.Count; i++)
            result = and ? Expression.AndAlso(result, Build(group.Children[i], mapping, parameter))
                : Expression.OrElse(result, Build(group.Children[i], mapping, parameter));
        return result;
    }

    private static Expression QueryValues(IQueryable query, Type targetType)
    {
        var queryType = query.ElementType;
        if (queryType != targetType)
            throw new InvalidOperationException($"Permission query element type '{queryType}' does not match '{targetType}'.");
        return query.Expression;
    }

    private static Expression Values(IReadOnlyCollection<object?> values, Type targetType)
    {
        var array = Array.CreateInstance(targetType, values.Count);
        var index = 0;
        foreach (var value in values) array.SetValue(ConvertValue(value, targetType), index++);
        return Expression.Constant(array, targetType.MakeArrayType());
    }

    private static object? ConvertValue(object? value, Type targetType)
    {
        var valueType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (value is JsonElement { ValueKind: JsonValueKind.Null }) value = null;
        if (value is null)
        {
            if (!ExpressionTools.IsNullable(targetType)) throw new InvalidOperationException($"Null is not valid for '{targetType}'.");
            return null;
        }
        if (valueType.IsInstanceOfType(value)) return value;
        try
        {
            if (value is JsonElement json) return JsonValue(json, valueType);
            // Runtime values must already have the mapped type; JSON performs checked deserialization.
            throw new InvalidOperationException($"Value type '{value.GetType()}' does not match '{targetType}'.");
        }
        catch (Exception exception) when (exception is JsonException or FormatException or InvalidCastException or OverflowException)
        {
            throw new InvalidOperationException($"Value cannot be converted to '{targetType}'.", exception);
        }
    }

    private static object? JsonValue(JsonElement value, Type targetType) => targetType == typeof(string) ? value.GetString()
        : targetType == typeof(Guid) ? value.GetGuid()
        : targetType == typeof(DateTime) ? value.GetDateTime()
        : targetType == typeof(DateTimeOffset) ? value.GetDateTimeOffset()
        : targetType == typeof(bool) ? value.GetBoolean()
        : targetType == typeof(int) ? value.GetInt32()
        : targetType == typeof(long) ? value.GetInt64()
        : targetType == typeof(decimal) ? value.GetDecimal()
        : value.Deserialize(targetType);

    private static Expression Constant(object? value, Type type) => value is not null && Nullable.GetUnderlyingType(type) is { } underlying
        ? Expression.Convert(Expression.Constant(value, underlying), type) : Expression.Constant(value, type);
}
