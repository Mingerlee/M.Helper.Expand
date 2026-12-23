using Microsoft.Extensions.DependencyInjection;

namespace M.Simple.Excel;

public interface IExcel
{
    Task ExportAsync<T>(Stream output, IEnumerable<T> rows, Action<ExcelOptions<T>>? configure = null,
        CancellationToken cancellationToken = default) where T : class;
    Task ExportAsync<T>(Stream output, IAsyncEnumerable<T> rows, Action<ExcelOptions<T>>? configure = null,
        CancellationToken cancellationToken = default) where T : class;
    IAsyncEnumerable<ExcelRowResult<T>> ImportAsync<T>(Stream input, Action<ExcelOptions<T>>? configure = null,
        CancellationToken cancellationToken = default) where T : class, new();
    Task<ExcelImportData<T>> ExcelImportAsync<T>(Stream input,
        Action<ExcelOptions<T>>? configure = null, CancellationToken token = default) where T : class, new();
    Task<ExcelImportData<T>> ExcelImportAsync<T>(FileInfo file,
        Action<ExcelOptions<T>>? configure = null, CancellationToken token = default) where T : class, new();
    Task<ExcelImportData<T>> ExcelImportAsync<T>(string filePath,
        Action<ExcelOptions<T>>? configure = null, CancellationToken token = default) where T : class, new();
    Task WriteWorkbookAsync(Stream output, Func<ExcelWorkbookWriter, Task> write);
}

public sealed class ExcelService : IExcel
{
    public Task ExportAsync<T>(Stream output, IEnumerable<T> rows, Action<ExcelOptions<T>>? configure = null,
        CancellationToken cancellationToken = default) where T : class =>
        Excel.ExportAsync(output, rows, configure, cancellationToken);

    public Task ExportAsync<T>(Stream output, IAsyncEnumerable<T> rows, Action<ExcelOptions<T>>? configure = null,
        CancellationToken cancellationToken = default) where T : class =>
        Excel.ExportAsync(output, rows, configure, cancellationToken);

    public IAsyncEnumerable<ExcelRowResult<T>> ImportAsync<T>(Stream input, Action<ExcelOptions<T>>? configure = null,
        CancellationToken cancellationToken = default) where T : class, new() =>
        Excel.ImportAsync<T>(input, configure, cancellationToken);

    public async Task<ExcelImportData<T>> ExcelImportAsync<T>(Stream input,
        Action<ExcelOptions<T>>? configure = null, CancellationToken token = default) where T : class, new()
    {
        var datas = new List<T>();
        var errors = new List<ExcelImportError>();
        var scanned = 0;
        var invalidRows = 0;
        try
        {
            await foreach (var row in Excel.ImportAsync<T>(input, configure, token).WithCancellation(token))
            {
                scanned++;
                if (!row.IsValid)
                {
                    invalidRows++;
                    errors.AddRange(row.Errors.Take(Math.Max(0, 100 - errors.Count)));
                    continue;
                }
                datas.Add(row.Value!);
            }
            var status = invalidRows == 0 ? ExcelImportStatus.Success : ExcelImportStatus.ValidationFailed;
            return new(new(scanned, invalidRows, errors, status), datas);
        }
        catch (Exception ex) when (ex is InvalidDataException or System.Xml.XmlException or FormatException or OverflowException)
        {
            return new(new(scanned, invalidRows, errors,
                ExcelImportStatus.InvalidWorkbook, "工作簿格式无效或超出导入限制。"), datas);
        }
    }

    public async Task<ExcelImportData<T>> ExcelImportAsync<T>(FileInfo file,
        Action<ExcelOptions<T>>? configure = null, CancellationToken token = default) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(file);
        await using var input = file.OpenRead();
        return await ExcelImportAsync(input, configure, token);
    }

    public Task<ExcelImportData<T>> ExcelImportAsync<T>(string filePath,
        Action<ExcelOptions<T>>? configure = null, CancellationToken token = default) where T : class, new() =>
        ExcelImportAsync(new FileInfo(filePath), configure, token);

    public async Task WriteWorkbookAsync(Stream output, Func<ExcelWorkbookWriter, Task> write)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(write);
        using var workbook = new ExcelWorkbookWriter(output);
        try { await write(workbook).ConfigureAwait(false); }
        catch { workbook.Abort(); throw; }
    }

}

public static class ExcelServiceCollectionExtensions
{
    public static IServiceCollection AddSimpleExcel(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddSingleton<IExcel, ExcelService>();
    }
}
