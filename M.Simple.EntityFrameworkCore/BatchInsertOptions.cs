namespace M.Simple.EntityFrameworkCore;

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
}
