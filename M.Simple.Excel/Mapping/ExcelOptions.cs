using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.ComponentModel.DataAnnotations;

namespace M.Simple.Excel;

public sealed class ExcelOptions<T> where T : class
{
    private readonly List<ExcelColumn<T>> columns = [];
    private readonly Dictionary<PropertyInfo, ExcelColumn<T>> configuredColumns = [];
    public string SheetName { get; set; } = typeof(T).GetCustomAttribute<ExcelSheetNameAttribute>(inherit: true)?.Name ?? "Sheet1";
    public int HeaderRow { get; set; } = 1;
    public bool FreezeHeader { get; set; } = true;
    public bool AutoFilter { get; set; } = true;
    public int MaxRowsPerSheet { get; set; } = 1_048_576;
    public CultureInfo Culture { get; set; } = CultureInfo.InvariantCulture;
    public ExcelImportLimits Limits { get; } = new();
    public ExcelFormulaMode FormulaMode { get; set; } = ExcelFormulaMode.CachedValue;

    public ExcelColumn<T> Column<TValue>(Expression<Func<T, TValue>> expression)
    {
        var column = ConfigureColumn(expression);
        if (!columns.Contains(column)) columns.Add(column);
        return column;
    }

    /// <summary>仅调整指定列的配置，保留默认列集合和顺序；不将该列加入显式选择的列集合。</summary>
    public ExcelColumn<T> ConfigureColumn<TValue>(Expression<Func<T, TValue>> expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        Expression body = expression.Body;
        if (body is UnaryExpression unary) body = unary.Operand;
        if (body is not MemberExpression { Member: PropertyInfo property, Expression: ParameterExpression })
            throw new ArgumentException("请选择实体的直接公共属性。", nameof(expression));
        if (property.GetMethod?.IsPublic != true || property.GetIndexParameters().Length != 0)
            throw new ArgumentException("属性必须具有公共 getter，且不能是索引器。", nameof(expression));
        // Use the reflected property from T so inherited properties share the same configuration.
        property = Properties.FirstOrDefault(p => p.Equals(property) || p.Name == property.Name && p.GetMethod!.GetBaseDefinition() == property.GetMethod.GetBaseDefinition())
            ?? throw new ArgumentException("请选择实体的公共实例属性。", nameof(expression));
        if (configuredColumns.TryGetValue(property, out var existing)) return existing;
        var column = new ExcelColumn<T>(property);
        configuredColumns.Add(property, column);
        return column;
    }

    internal IReadOnlyList<ExcelColumn<T>> GetColumns(bool import)
    {
        var result = columns.Count > 0 ? columns.ToArray() : Properties.Select(p => configuredColumns.TryGetValue(p, out var c) ? c : new ExcelColumn<T>(p)).ToArray();
        if (result.Length is 0 or > 16384) throw new ArgumentException("列数必须介于 1 和 16384。 ");
        if (result.Select(c => c.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != result.Length)
            throw new ArgumentException("映射的列标题不能重复。 ");
        if (import && result.Any(c => c.Property.SetMethod?.IsPublic != true))
            throw new ArgumentException("导入属性必须具有公共 setter。 ");
        if (HeaderRow < 1 || HeaderRow > 1_048_576 || MaxRowsPerSheet <= HeaderRow || MaxRowsPerSheet > 1_048_576)
            throw new ArgumentOutOfRangeException(nameof(HeaderRow));
        ArgumentNullException.ThrowIfNull(Culture);
        Limits.Validate();
        return result;
    }

    private static readonly PropertyInfo[] Properties = typeof(T).GetProperties(BindingFlags.Instance | BindingFlags.Public)
        .Where(p => p.GetMethod?.IsPublic == true && p.GetIndexParameters().Length == 0).ToArray();
}

public sealed class ExcelColumn<T> where T : class
{
    internal ExcelColumn(PropertyInfo property)
    {
        Property = property;
        Name = property.GetCustomAttribute<ExcelColumnTitleAttribute>(inherit: true)?.Title ?? property.Name;
        ValidationAttributes = property.GetCustomAttributes<ValidationAttribute>(inherit: true).ToArray();
    }
    internal PropertyInfo Property { get; }
    internal string Name { get; private set; }
    internal double ColumnWidth { get; private set; } = 18;
    internal string? NumberFormat { get; private set; }
    internal bool IsRequired { get; private set; }
    internal bool Text { get; private set; }
    internal Func<string?, object?>? Converter { get; private set; }
    internal Func<object?, string?>? Validator { get; private set; }
    internal ValidationAttribute[] ValidationAttributes { get; }
    public ExcelColumn<T> Title(string title) { ArgumentException.ThrowIfNullOrWhiteSpace(title); Name = title; return this; }
    public ExcelColumn<T> Width(double width) { if (!double.IsFinite(width) || width is <= 0 or > 255) throw new ArgumentOutOfRangeException(nameof(width)); ColumnWidth = width; return this; }
    public ExcelColumn<T> Format(string format) { ArgumentException.ThrowIfNullOrWhiteSpace(format); NumberFormat = format; return this; }
    public ExcelColumn<T> Required() { IsRequired = true; return this; }
    public ExcelColumn<T> AsText() { Text = true; return this; }
    public ExcelColumn<T> ConvertUsing(Func<string?, object?> converter) { Converter = converter ?? throw new ArgumentNullException(nameof(converter)); return this; }
    public ExcelColumn<T> Validate(Func<object?, string?> validator) { Validator = validator ?? throw new ArgumentNullException(nameof(validator)); return this; }
}

public enum ExcelFormulaMode { CachedValue, FormulaText, Reject }

public sealed class ExcelImportLimits
{
    public long MaxInputBytes { get; set; } = 128L * 1024 * 1024;
    public long MaxUncompressedBytes { get; set; } = 256L * 1024 * 1024;
    public int MaxEntries { get; set; } = 2048;
    public int MaxRows { get; set; } = 1_048_576;
    public int MaxColumns { get; set; } = 16384;
    public int MaxCellLength { get; set; } = 32767;
    public int MaxSharedStrings { get; set; } = 1_000_000;
    public long MaxSharedStringCharacters { get; set; } = 16L * 1024 * 1024;
    internal void Validate()
    {
        if (MaxInputBytes <= 0 || MaxUncompressedBytes <= 0 || MaxEntries <= 0 || MaxRows is <= 0 or > 1_048_576 ||
            MaxColumns is <= 0 or > 16384 || MaxCellLength is <= 0 or > 32767 || MaxSharedStrings <= 0 || MaxSharedStringCharacters <= 0)
            throw new ArgumentOutOfRangeException(nameof(ExcelImportLimits));
    }
}

public sealed record ExcelImportError(int RowNumber, string ColumnName, string? RawValue, string Message);
public sealed record ExcelRowResult<T>(int RowNumber, T? Value, IReadOnlyList<ExcelImportError> Errors)
{
    public bool IsValid => Errors.Count == 0;
}
