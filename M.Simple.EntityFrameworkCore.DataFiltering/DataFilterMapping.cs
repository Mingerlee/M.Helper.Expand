using System.Linq.Expressions;
using System.Text.Json;

namespace M.Simple.EntityFrameworkCore.DataFiltering;

public static class DataFilterMap
{
    public static DataFilterMapping<T> For<T>() where T : class => new();
}

public sealed class DataFilterMapping<T> where T : class
{
    private readonly Dictionary<string, FieldMapping> _fields = new(StringComparer.Ordinal);
    private readonly List<Expression<Func<T, bool>>> _required = [];
    internal IEnumerable<Expression<Func<T, bool>>> Required => _required;

    public static DataFilterMapping<T> FromJson(string json, IReadOnlySet<string>? allowedPaths = null)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
            throw new ArgumentException("Mapping configuration must be a JSON array.", nameof(json));
        var mapping = new DataFilterMapping<T>();
        foreach (var item in document.RootElement.EnumerateArray())
        {
            NamedSourceDataFilterScopeProvider.ValidateProperties(item, "name", "path", "kind", "elementPath");
            var name = item.GetProperty("name").GetString() ?? throw new ArgumentException("Mapping name is required.", nameof(json));
            var path = item.GetProperty("path").GetString() ?? throw new ArgumentException("Mapping path is required.", nameof(json));
            var kind = item.GetProperty("kind").GetString();
            var elementPath = item.TryGetProperty("elementPath", out var element) ? element.GetString() : null;
            var fullPath = elementPath is null ? path : $"{path}[].{elementPath}";
            if (allowedPaths is not null && !allowedPaths.Contains(fullPath))
                throw new InvalidOperationException($"Mapping path '{fullPath}' is not allowed.");
            if (kind == "field" && elementPath is null) mapping.Field(name, path);
            else if (kind == "collection") mapping.Collection(name, path, elementPath);
            else throw new ArgumentException($"Unsupported mapping kind '{kind}'.", nameof(json));
        }
        return mapping;
    }

    public DataFilterMapping<T> Field<TValue>(string name, Expression<Func<T, TValue>> field) => Add(name, field, null);
    public DataFilterMapping<T> Field(string name, string propertyPath) => Add(name, ExpressionTools.PathLambda(typeof(T), propertyPath), null);
    public DataFilterMapping<T> Collection<TValue>(string name, Expression<Func<T, IEnumerable<TValue>?>> field) => Add(name, field, null, true);
    public DataFilterMapping<T> Collection<TElement, TValue>(string name, Expression<Func<T, IEnumerable<TElement>?>> field,
        Expression<Func<TElement, TValue>> element) => Add(name, field, element, true);

    public DataFilterMapping<T> Collection(string name, string propertyPath, string? elementPath = null)
    {
        var field = ExpressionTools.PathLambda(typeof(T), propertyPath);
        var elementType = ExpressionTools.ElementType(field.ReturnType);
        return Add(name, field, elementPath is null ? null : ExpressionTools.PathLambda(elementType, elementPath), true);
    }

    public DataFilterMapping<T> Collection<TValue>(string name, string propertyPath)
    {
        var field = ExpressionTools.PathLambda(typeof(T), propertyPath);
        if (ExpressionTools.ElementType(field.ReturnType) != typeof(TValue))
            throw new ArgumentException($"'{propertyPath}' is not a collection of '{typeof(TValue)}'.", nameof(propertyPath));
        return Add(name, field, null, true);
    }

    public DataFilterMapping<T> Require(Expression<Func<T, bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        _required.Add(predicate);
        return this;
    }

    internal FieldMapping Get(string name) => _fields.TryGetValue(name, out var field) ? field
        : throw new InvalidOperationException($"Field '{name}' is not mapped for '{typeof(T).Name}'.");

    private DataFilterMapping<T> Add(string name, LambdaExpression field, LambdaExpression? element, bool collection = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(field);
        ExpressionTools.ValidatePath(field);
        if (element is not null) ExpressionTools.ValidatePath(element);
        if (collection) _ = ExpressionTools.ElementType(field.ReturnType);
        else if (field.ReturnType != typeof(string) && typeof(System.Collections.IEnumerable).IsAssignableFrom(field.ReturnType))
            throw new ArgumentException("Use Collection to map collection fields.", nameof(field));
        if (!_fields.TryAdd(name, new FieldMapping(field, element, collection)))
            throw new InvalidOperationException($"A field named '{name}' is already mapped.");
        return this;
    }
}

internal sealed record FieldMapping(LambdaExpression Selector, LambdaExpression? Element, bool Collection);
