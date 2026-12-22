namespace M.Simple.Excel;

/// <summary>指定实体默认使用的工作表名称；配置回调可以覆盖。</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class ExcelSheetNameAttribute : Attribute
{
    public ExcelSheetNameAttribute(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    public string Name { get; }
}
