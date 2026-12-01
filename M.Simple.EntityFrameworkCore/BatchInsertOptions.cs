namespace M.Simple.EntityFrameworkCore;

public enum BatchInsertMode
{
    /// <summary>Use provider-native bulk copy when available; otherwise use parameterized multi-row INSERT.</summary>
    Auto,
    /// <summary>Use parameterized multi-row INSERT.</summary>
    ParameterizedSql,
    /// <summary>Require the provider-native bulk copy API and fail if it is unavailable.</summary>
    NativeBulkCopy
}

/// <summary>Limits for immediate, parameterized inserts without generated-value return.</summary>
public sealed class BatchInsertOptions
{
    /// <summary>Rows committed together when the context has no current transaction. Default: 1000.</summary>
    public int BatchSize { get; set; } = 1000;

    /// <summary>
    /// Maximum rows per SQL statement. Null selects 1000 for MySQL and 20 for SQL Server.
    /// Provider parameter limits may reduce this further. Reduce this for large text/binary values.
    /// </summary>
    public int? MaxRowsPerStatement { get; set; }

    /// <summary>Transport selection. Auto prefers native MySqlBulkCopy/SqlBulkCopy and falls back to parameterized SQL.</summary>
    public BatchInsertMode Mode { get; set; } = BatchInsertMode.Auto;
}
