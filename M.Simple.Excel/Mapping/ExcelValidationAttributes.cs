using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace M.Simple.Excel;

/// <summary>限制小数位数，不改变导入值。空值交给 Required 校验。</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ExcelDecimalScaleAttribute : ValidationAttribute
{
    public ExcelDecimalScaleAttribute(int scale) : base("{0}的小数位数超出限制。")
    {
        if (scale is < 0 or > 28) throw new ArgumentOutOfRangeException(nameof(scale));
        Scale = scale;
    }
    public int Scale { get; }
    public override bool IsValid(object? value) => value is null || value is decimal number && decimal.Round(number, Scale) == number;
}

/// <summary>限制 DateTime/DateOnly 范围，端点包含在内，日期使用 yyyy-MM-dd。</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class ExcelDateRangeAttribute : ValidationAttribute
{
    private readonly DateTime minimum;
    private readonly DateTime maximum;
    public ExcelDateRangeAttribute(string minimum, string? maximum = null) : base("{0}超出允许的日期范围。")
    {
        this.minimum = DateTime.ParseExact(minimum, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var end = maximum is null ? DateTime.MaxValue.Date : DateTime.ParseExact(maximum, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        this.maximum = end == DateTime.MaxValue.Date ? DateTime.MaxValue : end.AddDays(1).AddTicks(-1);
        if (this.maximum < this.minimum) throw new ArgumentException("结束日期不能早于开始日期。", nameof(maximum));
    }
    public override bool IsValid(object? value) => value switch
    {
        null => true,
        DateTime date => date >= minimum && date <= maximum,
        DateOnly date => date.ToDateTime(TimeOnly.MinValue) >= minimum && date.ToDateTime(TimeOnly.MinValue) <= maximum,
        _ => false
    };
}
