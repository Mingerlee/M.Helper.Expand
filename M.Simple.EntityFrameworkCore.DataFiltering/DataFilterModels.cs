namespace M.Simple.EntityFrameworkCore.DataFiltering;

public enum DataFilterScopeMode { All, None, Restricted }
public enum DataFilterOperator { Equal, In, GreaterThan, GreaterThanOrEqual, LessThan, LessThanOrEqual, Between, IsNull, Overlaps, CoveredBy, ContainsAll }
public enum DataFilterGroupOperator { And, Or }

/// <summary>Identity and resource values must come from trusted server context.</summary>
public sealed record DataFilterContext(string SubjectId, string Resource, string Action, string? TenantId = null);

public sealed record DataFilterScope(DataFilterScopeMode Mode, DataFilterNode? Rule = null)
{
    public static DataFilterScope All { get; } = new(DataFilterScopeMode.All);
    public static DataFilterScope None { get; } = new(DataFilterScopeMode.None);
    public static DataFilterScope Restricted(DataFilterNode rule) => new(DataFilterScopeMode.Restricted,
        rule ?? throw new ArgumentNullException(nameof(rule)));
}

public abstract record DataFilterNode;

public sealed record DataFilterCondition(string Field, DataFilterOperator Operator, IReadOnlyCollection<object?> Values,
    IQueryable? Query = null) : DataFilterNode;

public sealed record DataFilterGroup(DataFilterGroupOperator Operator, IReadOnlyList<DataFilterNode> Children)
    : DataFilterNode;

public static class DataFilter
{
    public static DataFilterNode Equal<T>(string field, T value) => Condition(field, DataFilterOperator.Equal, [value]);
    public static DataFilterNode In<T>(string field, IEnumerable<T> values) => Condition(field, DataFilterOperator.In, values);
    public static DataFilterNode In<T>(string field, IEnumerable<T?> values) where T : struct => Condition(field, DataFilterOperator.In, values);
    public static DataFilterNode InQuery<T>(string field, IQueryable<T> values) => Query(field, DataFilterOperator.In, values);
    public static DataFilterNode InQuery<T>(string field, IQueryable<T?> values) where T : struct => Query(field, DataFilterOperator.In, values);
    public static DataFilterNode GreaterThan<T>(string field, T value) => Condition(field, DataFilterOperator.GreaterThan, [value]);
    public static DataFilterNode GreaterThanOrEqual<T>(string field, T value) => Condition(field, DataFilterOperator.GreaterThanOrEqual, [value]);
    public static DataFilterNode LessThan<T>(string field, T value) => Condition(field, DataFilterOperator.LessThan, [value]);
    public static DataFilterNode LessThanOrEqual<T>(string field, T value) => Condition(field, DataFilterOperator.LessThanOrEqual, [value]);
    public static DataFilterNode Between<T>(string field, T min, T max) => Condition(field, DataFilterOperator.Between, [min, max]);
    public static DataFilterNode IsNull(string field) => Condition<object>(field, DataFilterOperator.IsNull, []);
    public static DataFilterNode Overlaps<TValue>(string field, IEnumerable<TValue> values)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        ArgumentNullException.ThrowIfNull(values);
        return new DataFilterCondition(field, DataFilterOperator.Overlaps, values.Cast<object?>().ToArray());
    }

    public static DataFilterNode OverlapsQuery<T>(string field, IQueryable<T> values) => Query(field, DataFilterOperator.Overlaps, values);
    public static DataFilterNode CoveredBy<T>(string field, IEnumerable<T> values) => Condition(field, DataFilterOperator.CoveredBy, values);
    public static DataFilterNode ContainsAll<T>(string field, IEnumerable<T> values) => Condition(field, DataFilterOperator.ContainsAll, values);
    public static DataFilterNode And(params DataFilterNode[] children) => Group(DataFilterGroupOperator.And, children);
    public static DataFilterNode And(IEnumerable<DataFilterNode> children) => Group(DataFilterGroupOperator.And, children);
    public static DataFilterNode Or(params DataFilterNode[] children) => Group(DataFilterGroupOperator.Or, children);
    public static DataFilterNode Or(IEnumerable<DataFilterNode> children) => Group(DataFilterGroupOperator.Or, children);

    private static DataFilterNode Condition<T>(string field, DataFilterOperator op, IEnumerable<T> values)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        ArgumentNullException.ThrowIfNull(values);
        return new DataFilterCondition(field, op, values.Cast<object?>().ToArray());
    }

    private static DataFilterNode Query<T>(string field, DataFilterOperator op, IQueryable<T> values)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        ArgumentNullException.ThrowIfNull(values);
        return new DataFilterCondition(field, op, [], values);
    }

    private static DataFilterNode Group(DataFilterGroupOperator op, IEnumerable<DataFilterNode> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        var items = children.ToArray();
        if (items.Length == 0 || items.Any(x => x is null))
            throw new ArgumentException("A filter group requires at least one non-null child.", nameof(children));
        return new DataFilterGroup(op, items);
    }
}
