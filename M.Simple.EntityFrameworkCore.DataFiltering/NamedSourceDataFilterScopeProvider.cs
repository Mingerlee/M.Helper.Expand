using System.Text.Json;

namespace M.Simple.EntityFrameworkCore.DataFiltering;

/// <summary>Resolves a restricted JSON rule tree. Keep providers scoped when value sources use scoped services.</summary>
public sealed class NamedSourceDataFilterScopeProvider : IDataFilterScopeProvider
{
    private readonly IDataFilterValueSource _source;
    private readonly JsonElement _rule;

    public NamedSourceDataFilterScopeProvider(IDataFilterValueSource source, string definitionJson)
    {
        ArgumentNullException.ThrowIfNull(source);
        _source = source;
        using var document = JsonDocument.Parse(definitionJson, new JsonDocumentOptions { MaxDepth = 64 });
        _rule = document.RootElement.Clone();
    }

    public async Task<DataFilterScope> GetScopeAsync(DataFilterContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        // Per-call caching reuses a source inside a rule without sharing user values between requests.
        var sources = new Dictionary<string, IReadOnlyCollection<object?>>(StringComparer.Ordinal);
        var rule = await ReadNode(_rule, context, sources, cancellationToken).ConfigureAwait(false);
        return DataFilterScope.Restricted(rule);
    }

    private async Task<DataFilterNode> ReadNode(JsonElement node, DataFilterContext context,
        Dictionary<string, IReadOnlyCollection<object?>> sources, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty("operator", out var opNode))
            throw new InvalidOperationException("Every filter node requires an operator.");
        var op = opNode.GetString();
        if (op is "and" or "or")
        {
            ValidateProperties(node, "operator", "children");
            if (!node.TryGetProperty("children", out var children) || children.ValueKind != JsonValueKind.Array)
                throw new InvalidOperationException("A filter group requires children.");
            var resolved = new List<DataFilterNode>();
            foreach (var child in children.EnumerateArray())
                resolved.Add(await ReadNode(child, context, sources, cancellationToken).ConfigureAwait(false));
            return op == "and" ? DataFilter.And(resolved) : DataFilter.Or(resolved);
        }

        ValidateProperties(node, "operator", "field", "source", "values");
        var operation = op switch
        {
            "overlaps" => DataFilterOperator.Overlaps,
            "coveredBy" => DataFilterOperator.CoveredBy,
            "containsAll" => DataFilterOperator.ContainsAll,
            "equal" => DataFilterOperator.Equal,
            "in" => DataFilterOperator.In,
            "greaterThan" => DataFilterOperator.GreaterThan,
            "greaterThanOrEqual" => DataFilterOperator.GreaterThanOrEqual,
            "lessThan" => DataFilterOperator.LessThan,
            "lessThanOrEqual" => DataFilterOperator.LessThanOrEqual,
            "between" => DataFilterOperator.Between,
            "isNull" => DataFilterOperator.IsNull,
            _ => throw new InvalidOperationException($"Unsupported dynamic operator '{op}'.")
        };
        var field = node.GetProperty("field").GetString();
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        var hasSource = node.TryGetProperty("source", out var sourceNode);
        var hasValues = node.TryGetProperty("values", out var valuesNode);
        if (operation == DataFilterOperator.IsNull)
        {
            if (hasSource || hasValues) throw new InvalidOperationException("IsNull accepts neither source nor values.");
            return DataFilter.IsNull(field);
        }
        if (hasSource == hasValues) throw new InvalidOperationException("A condition requires exactly one of source or values.");

        IReadOnlyCollection<object?> values;
        if (hasSource)
        {
            var sourceName = sourceNode.GetString();
            ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
            if (!sources.TryGetValue(sourceName, out values!))
            {
                values = (await _source.GetValuesAsync(context, sourceName, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Source '{sourceName}' returned null.")).ToArray();
                sources.Add(sourceName, values);
            }
        }
        else
        {
            if (valuesNode.ValueKind != JsonValueKind.Array) throw new InvalidOperationException("Values must be a JSON array.");
            values = valuesNode.EnumerateArray().Select(value => (object?)value.Clone()).ToArray();
        }
        return new DataFilterCondition(field, operation, values);
    }

    internal static void ValidateProperties(JsonElement node, params string[] allowed)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in node.EnumerateObject())
            if (!allowed.Contains(property.Name, StringComparer.Ordinal) || !seen.Add(property.Name))
                throw new InvalidOperationException($"Unknown or duplicate configuration property '{property.Name}'.");
    }
}

/// <summary>Only explicitly registered names can be used by configuration.</summary>
public sealed class NamedDataFilterValueSource : IDataFilterValueSource
{
    private readonly Dictionary<string, Func<DataFilterContext, CancellationToken, Task<IReadOnlyCollection<object?>>>> _sources;

    public NamedDataFilterValueSource(IReadOnlyDictionary<string, Func<DataFilterContext, CancellationToken, Task<IReadOnlyCollection<object?>>>> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        _sources = new(sources, StringComparer.Ordinal);
        foreach (var (name, resolver) in _sources)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(resolver);
        }
    }

    public Task<IReadOnlyCollection<object?>> GetValuesAsync(DataFilterContext context, string source, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return _sources.TryGetValue(source, out var resolver) ? resolver(context, cancellationToken)
            : throw new InvalidOperationException($"Permission source '{source}' is not registered.");
    }
}
