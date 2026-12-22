using M.Simple.Excel;
using System.ComponentModel.DataAnnotations;

var directory = Path.GetFullPath(args.FirstOrDefault() ?? Path.Combine("artifacts", "excel-sample"));
Directory.CreateDirectory(directory);
var path = Path.Combine(directory, "订单.xlsx");
using (var output = File.Create(path))
using (var workbook = new ExcelWorkbookWriter(output))
{
    await workbook.WriteSheetAsync(GetOrders());
    await workbook.WriteSheetAsync(Array.Empty<Order>(), o => o.SheetName = "导入模板");
    // 特殊列覆盖：只调整订单号宽度，保留全部列及特性。
    await workbook.WriteSheetAsync(GetOrders(), o =>
    {
        o.SheetName = "特殊列示例";
        o.ConfigureColumn(x => x.OrderNo).Width(120);
    });
}

var succeeded = 0;
using (var input = File.OpenRead(path))
{
    await foreach (var row in Excel.ImportAsync<Order>(input))
    {
        if (!row.IsValid) throw new InvalidOperationException(string.Join("; ", row.Errors.Select(e => $"第{e.RowNumber}行 {e.ColumnName}: {e.Message}")));
        succeeded++;
        Console.WriteLine($"第{row.RowNumber}行：{row.Value!.OrderNo} / {row.Value.Amount:0.0000} / {row.Value.CreatedAt:yyyy-MM-dd HH:mm:ss}");
    }
}
if (succeeded != 2) throw new InvalidOperationException("导入行数不符合预期。 ");

// 生成业务校验失败示例，验证失败行不会中断后续行。
using var invalid = new MemoryStream();
await Excel.ExportAsync(invalid, new[] { new Order { OrderNo = "", Amount = -1, CreatedAt = DateTime.Today } });
invalid.Position = 0;
await foreach (var row in Excel.ImportAsync<Order>(invalid))
{
    if (row.IsValid || row.Errors.Count != 2) throw new InvalidOperationException("业务校验未生效。 ");
    foreach (var error in row.Errors) Console.WriteLine($"错误：第{error.RowNumber}行 {error.ColumnName}，{error.Message}");
}
Console.WriteLine($"验证通过，成功导入 {succeeded} 行。文件：{path}");

static async IAsyncEnumerable<Order> GetOrders()
{
    await Task.Yield();
    yield return new Order { OrderNo = "001234567890123456789", Amount = 123.4567m, CreatedAt = new DateTime(2026, 12, 21, 9, 30, 0), Enabled = true };
    yield return new Order { OrderNo = "000000000000000000002", Amount = 20m, CreatedAt = new DateTime(2026, 12, 21, 10, 0, 0) };
}

[ExcelSheetName("订单")]
public sealed class Order
{
    [ExcelColumnTitle("订单号")]
    [Required(ErrorMessage = "订单号不能为空")]
    [MaxLength(64)]
    public string? OrderNo { get; set; }
    [ExcelColumnTitle("金额")]
    [Range(typeof(decimal), "0", "999999999999.9999")]
    [ExcelDecimalScale(4)]
    public decimal Amount { get; set; }
    [ExcelColumnTitle("创建时间")]
    [ExcelDateRange("1900-01-01")]
    public DateTime CreatedAt { get; set; }
    [ExcelColumnTitle("有效")]
    public bool Enabled { get; set; }
}
