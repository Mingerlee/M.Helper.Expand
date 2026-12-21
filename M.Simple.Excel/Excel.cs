using System.Runtime.CompilerServices;

namespace M.Simple.Excel;

public static class Excel
{
    public static Task ExportAsync<T>(Stream output, IEnumerable<T> rows, Action<ExcelOptions<T>>? configure = null, CancellationToken cancellationToken = default) where T : class
        => ExportAsync(output, AsAsync(rows, cancellationToken), configure, cancellationToken);

    public static async Task ExportAsync<T>(Stream output, IAsyncEnumerable<T> rows, Action<ExcelOptions<T>>? configure = null, CancellationToken cancellationToken = default) where T : class
    {
        using var workbook = new ExcelWorkbookWriter(output);
        try { await workbook.WriteSheetAsync(rows, configure, cancellationToken).ConfigureAwait(false); }
        catch { workbook.Abort(); throw; }
    }

    public static IAsyncEnumerable<ExcelRowResult<T>> ImportAsync<T>(Stream input, Action<ExcelOptions<T>>? configure = null, CancellationToken cancellationToken = default) where T : class, new()
        => ExcelImporter.Read<T>(input, configure, cancellationToken);

    internal static async IAsyncEnumerable<T> AsAsync<T>(IEnumerable<T> rows, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rows);
        await Task.CompletedTask;
        foreach (var row in rows) { cancellationToken.ThrowIfCancellationRequested(); yield return row; }
    }
}
