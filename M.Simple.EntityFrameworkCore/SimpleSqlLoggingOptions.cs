namespace M.Simple.EntityFrameworkCore;

public sealed class SimpleSqlLoggingOptions
{
    public TimeSpan SlowCommandThreshold { get; set; } = TimeSpan.FromSeconds(1);
    public bool LogParameterValues { get; set; }
    /// <summary>Required when logging values. Receives parameter name and value; must redact sensitive data.</summary>
    public Func<string, object?, object?>? ParameterValueFormatter { get; set; }
    public int MaxSqlLength { get; set; } = 16000;
    public int MaxParametersLength { get; set; } = 8000;
}
