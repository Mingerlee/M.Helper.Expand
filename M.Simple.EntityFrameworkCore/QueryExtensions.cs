using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;

namespace M.Simple.EntityFrameworkCore;

public sealed record PageResult<T>(IReadOnlyList<T> Items, int TotalCount, int PageNumber, int PageSize)
{
    public long TotalPages => (TotalCount + (long)PageSize - 1) / PageSize;
}

/// <summary>Contains dynamically selected page items and the total number of matching rows.</summary>
public sealed class PaginationModel
{
    public List<dynamic> Items { get; set; }
    public int TotalCount { get; set; }

    public PaginationModel(List<dynamic> items, int totalCount)
    {
        Items = items;
        TotalCount = totalCount;
    }
}

public static class QueryExtensions
{
    /// <summary>Applies registered dynamic filters, sorting and field projection before returning one page.</summary>
    public static async Task<PaginationModel> ToDynamicPageAsync<T>(this IQueryable<T> source,
        IEnumerable<string> pageFields, DynamicPageFields<T> fieldDefinitions, DynamicPageQueryModel? query = null,
        int pageIndex = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(pageFields);
        ArgumentNullException.ThrowIfNull(fieldDefinitions);
        if (pageIndex < 1) throw new ArgumentOutOfRangeException(nameof(pageIndex));
        if (pageSize < 1) throw new ArgumentOutOfRangeException(nameof(pageSize));

        var fieldNames = pageFields.ToArray();
        if (fieldNames.Length == 0) throw new ArgumentException("At least one page field is required.", nameof(pageFields));

        if (fieldNames.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Page fields cannot be empty.", nameof(pageFields));
        if (fieldNames.Distinct(StringComparer.Ordinal).Count() != fieldNames.Length)
            throw new ArgumentException("Page fields cannot contain duplicates.", nameof(pageFields));

        var parameter = Expression.Parameter(typeof(T), "item");
        var dictionaryAdd = typeof(Dictionary<string, object?>).GetMethod(nameof(Dictionary<string, object?>.Add))!;
        var initializers = new List<ElementInit>();
        foreach (var field in fieldNames)
        {
            var definition = fieldDefinitions.GetRequired(field);
            var value = ExpressionParameterReplacer.Replace(definition.Selector.Body,
                definition.Selector.Parameters[0], parameter);
            initializers.Add(Expression.ElementInit(dictionaryAdd,
                Expression.Constant(field), Expression.Convert(value, typeof(object))));
        }

        var projection = Expression.Lambda<Func<T, Dictionary<string, object?>>>(
            Expression.ListInit(Expression.New(typeof(Dictionary<string, object?>)), initializers), parameter);

        var filtered = source;
        if (query is not null)
        {
            if (query.Filter is not null)
                filtered = filtered.Where(fieldDefinitions.BuildPredicate(query.Filter));
        }

        var totalCount = await filtered.CountAsync(cancellationToken).ConfigureAwait(false);
        if (query is { Sorts.Count: > 0 })
            filtered = fieldDefinitions.ApplySorts(filtered, query.Sorts);
        var skip = checked((pageIndex - 1) * pageSize);
        var items = (await filtered.Skip(skip).Take(pageSize).Select(projection).ToListAsync(cancellationToken)
            .ConfigureAwait(false)).Cast<dynamic>().ToList();

        return new PaginationModel(items, totalCount);
    }

    /// <summary>Builds a query shape, then applies dynamic filtering and paging to its rows.</summary>
    public static Task<PaginationModel> ToDynamicPageAsync<TSource, TRow>(this IQueryable<TSource> source,
        IEnumerable<string> pageFields, IDynamicPageQueryShape<TSource, TRow> shape,
        DynamicPageQueryModel? query = null, int pageIndex = 1, int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(shape);
        var rows = shape.BuildQuery(source);
        ArgumentNullException.ThrowIfNull(rows);
        return rows.ToDynamicPageAsync(pageFields, shape.Fields, query, pageIndex, pageSize, cancellationToken);
    }

    /// <summary>Applies inclusive optional bounds. A missing bound adds no condition.</summary>
    public static IQueryable<T> WhereBetween<T, TValue>(this IQueryable<T> source,
        Expression<Func<T, TValue>> selector, TValue? minimum, TValue? maximum) where TValue : struct
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(selector);
        Expression? body = null;
        if (minimum.HasValue)
            body = Expression.GreaterThanOrEqual(selector.Body, Expression.Constant(minimum.Value));
        if (maximum.HasValue)
        {
            var upper = Expression.LessThanOrEqual(selector.Body, Expression.Constant(maximum.Value));
            body = body is null ? upper : Expression.AndAlso(body, upper);
        }
        return body is null ? source : source.Where(Expression.Lambda<Func<T, bool>>(body, selector.Parameters));
    }

    /// <summary>Combines predicates with OR. An empty array adds no condition.</summary>
    public static IQueryable<T> WhereAny<T>(this IQueryable<T> source,
        params Expression<Func<T, bool>>[] predicates)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(predicates);
        if (predicates.Length == 0) return source;
        var parameter = Expression.Parameter(typeof(T), "entity");
        Expression? body = null;
        foreach (var predicate in predicates)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            var next = new ReplaceParameterVisitor(predicate.Parameters[0], parameter).Visit(predicate.Body)!;
            body = body is null ? next : Expression.OrElse(body, next);
        }
        return source.Where(Expression.Lambda<Func<T, bool>>(body!, parameter));
    }

    /// <summary>
    /// Reads untracked batches ordered by a unique, non-null, immutable key supporting the greater-than operator.
    /// Replaces existing ordering. Use an unpaged query; reads do not provide a snapshot across batches.
    /// </summary>
    public static async IAsyncEnumerable<IReadOnlyList<T>> ToBatchesAsync<T, TKey>(this IQueryable<T> source,
        Expression<Func<T, TKey>> keySelector, int batchSize = 1000,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
        where T : class where TKey : struct
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(keySelector);
        if (batchSize < 1) throw new ArgumentOutOfRangeException(nameof(batchSize));
        if (keySelector.Body is not MemberExpression { Member: System.Reflection.PropertyInfo } member
            || member.Expression != keySelector.Parameters[0])
            throw new ArgumentException("Select a direct unique scalar key property.", nameof(keySelector));
        var keyType = typeof(TKey);
        if (keyType == typeof(Guid) || keyType.IsEnum || keyType == typeof(bool))
            throw new NotSupportedException("Batch keys must be numeric or date/time values; Guid and enum keys are not supported.");
        // Validate the operator before issuing any query. Provider SQL translation is still required.
        try { _ = Expression.GreaterThan(keySelector.Body, Expression.Default(typeof(TKey))); }
        catch (InvalidOperationException error)
        {
            throw new NotSupportedException("Batch keys must support the greater-than operator, such as numeric or DateTime keys.", error);
        }
        var readKey = keySelector.Compile();
        var query = source.AsNoTracking();
        var hasCursor = false;
        var cursor = default(TKey);
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var pageQuery = query;
            if (hasCursor)
            {
                var after = Expression.GreaterThan(keySelector.Body, Expression.Constant(cursor));
                pageQuery = pageQuery.Where(Expression.Lambda<Func<T, bool>>(after, keySelector.Parameters));
            }
            var items = await pageQuery.OrderBy(keySelector).Take(batchSize).ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            if (items.Count == 0) yield break;
            // Capture before handing entities to the caller, who may modify or delete them.
            cursor = readKey(items[^1]);
            hasCursor = true;
            yield return items;
            if (items.Count < batchSize) yield break;
        }
    }

    private sealed class ReplaceParameterVisitor(ParameterExpression source, ParameterExpression target) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == source ? target : base.VisitParameter(node);
    }

    public static IQueryable<T> WhereIf<T>(this IQueryable<T> source, bool condition, Expression<Func<T, bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(predicate);
        return condition ? source.Where(predicate) : source;
    }

    /// <summary>Requires stable ordering including a unique tie breaker. Count and rows are separate queries.</summary>
    public static async Task<PageResult<T>> ToPageAsync<T>(this IQueryable<T> source,
        int pageNumber = 1, int pageSize = 20, CancellationToken cancellationToken = default,
        SimpleEfCoreOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        var max = options?.MaxPageSize ?? 200;
        if (max < 1) throw new ArgumentOutOfRangeException(nameof(options));
        if (pageNumber < 1) throw new ArgumentOutOfRangeException(nameof(pageNumber));
        if (pageSize < 1 || pageSize > max) throw new ArgumentOutOfRangeException(nameof(pageSize));
        var skip = checked((pageNumber - 1) * pageSize);
        var total = await source.CountAsync(cancellationToken);
        var items = await source.Skip(skip).Take(pageSize).ToListAsync(cancellationToken);
        return new(items, total, pageNumber, pageSize);
    }
}
