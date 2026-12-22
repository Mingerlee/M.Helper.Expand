namespace M.Simple.Excel;

/// <summary>指定属性在 Excel 导入和导出中的列标题。显式 Title 配置优先。</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ExcelColumnTitleAttribute : Attribute
{
    public ExcelColumnTitleAttribute(string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        Title = title;
    }

    public string Title { get; }
}
