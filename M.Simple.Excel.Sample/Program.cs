using M.Simple.Excel;

var directory = Path.GetFullPath(args.FirstOrDefault() ?? Path.Combine("artifacts", "excel-sample"));
Directory.CreateDirectory(directory);
var path = Path.Combine(directory, "订单.xlsx");
using (var output = File.Create(path))
using (var workbook = new ExcelWorkbookWriter(output))
{
    await workbook.WriteSheetAsync(GetOrders(), Configure);
    await workbook.WriteSheetAsync(Array.Empty<Order>(), o => { Configure(o); o.SheetName = "导入模板"; });
}

var succeeded = 0;
using (var input = File.OpenRead(path))
{
    await foreach (var row in Excel.ImportAsync<Order>(input, Configure))
    {
        if (!row.IsValid) throw new InvalidOperationException(string.Join("; ", row.Errors.Select(e => $"第{e.RowNumber}行 {e.ColumnName}: {e.Message}")));
        succeeded++;
        Console.WriteLine($"第{row.RowNumber}行：{row.Value!.OrderNo} / {row.Value.Amount:0.0000} / {row.Value.CreatedAt:yyyy-MM-dd HH:mm:ss}");
    }
}
if (succeeded != 2) throw new InvalidOperationException("导入行数不符合预期。 ");

// 生成业务校验失败示例，验证失败行不会中断后续行。
using var invalid = new MemoryStream();
await Excel.ExportAsync(invalid, new[] { new Order { OrderNo = "", Amount = -1, CreatedAt = DateTime.Today } }, Configure);
invalid.Position = 0;
await foreach (var row in Excel.ImportAsync<Order>(invalid, Configure))
{
    if (row.IsValid || row.Errors.Count != 2) throw new InvalidOperationException("业务校验未生效。 ");
    foreach (var error in row.Errors) Console.WriteLine($"错误：第{error.RowNumber}行 {error.ColumnName}，{error.Message}");
}
Console.WriteLine($"验证通过，成功导入 {succeeded} 行。文件：{path}");

static void Configure(ExcelOptions<Order> options)
{
    options.SheetName = "订单";
    options.Column(x => x.OrderNo).Title("订单号").Width(28).AsText().Required();
    options.Column(x => x.Amount).Title("金额").Format("0.0000").Validate(v => (decimal)v! >= 0 ? null : "金额不能小于零");
    options.Column(x => x.CreatedAt).Title("创建时间").Width(24).Format("yyyy-mm-dd hh:mm:ss");
    options.Column(x => x.Enabled).Title("有效");
}

static async IAsyncEnumerable<Order> GetOrders()
{
    await Task.Yield();
    yield return new Order { OrderNo = "001234567890123456789", Amount = 123.4567m, CreatedAt = new DateTime(2026, 12, 21, 9, 30, 0), Enabled = true };
    yield return new Order { OrderNo = "000000000000000000002", Amount = 20m, CreatedAt = new DateTime(2026, 12, 21, 10, 0, 0) };
}

public sealed class Order
{
    public string? OrderNo { get; set; }
    public decimal Amount { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool Enabled { get; set; }
}
