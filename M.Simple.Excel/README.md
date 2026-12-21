# M.Simple.Excel

.NET 8 独立 `.xlsx` 数据导入导出包，只使用 .NET 自带 ZIP/XML 类库。没有第三方运行时依赖，不依赖其他 M.Simple 包，无需安装 Office。

## 引用

仓库内项目使用：

```xml
<ProjectReference Include="../M.Simple.Excel/M.Simple.Excel.csproj" />
```

发布后可使用 `dotnet add package M.Simple.Excel`。本地打包：

```powershell
dotnet pack M.Simple.Excel/M.Simple.Excel.csproj -c Release -o artifacts/packages
```

## 完整业务调用

```csharp
using M.Simple.Excel;

public sealed class Order
{
    public string? OrderNo { get; set; }
    public decimal Amount { get; set; }
    public DateTime CreatedAt { get; set; }
}

static void Configure(ExcelOptions<Order> options)
{
    options.SheetName = "订单";
    options.HeaderRow = 1;
    options.FreezeHeader = true;
    options.AutoFilter = true;
    options.MaxRowsPerSheet = 1_048_576; // 含表头，超过后自动拆分为订单_2等
    options.Column(x => x.OrderNo).Title("订单号").Width(28).AsText().Required();
    options.Column(x => x.Amount).Title("金额").Format("0.0000")
        .Validate(v => (decimal)v! >= 0 ? null : "金额不能小于零");
    options.Column(x => x.CreatedAt).Title("创建时间").Width(24)
        .Format("yyyy-mm-dd hh:mm:ss");
}

// orders 支持 IEnumerable<Order> 或 IAsyncEnumerable<Order>。
using (var output = File.Create("订单.xlsx"))
{
    await Excel.ExportAsync(output, orders, Configure, cancellationToken);
}

using (var input = File.OpenRead("订单.xlsx"))
{
    await foreach (var row in Excel.ImportAsync<Order>(input, Configure, cancellationToken))
    {
        if (!row.IsValid)
        {
            foreach (var error in row.Errors)
                Console.WriteLine($"第{error.RowNumber}行 {error.ColumnName}: {error.RawValue}，{error.Message}");
            continue;
        }
        // 按批次收集 row.Value，交给业务服务验证、匹配并入库。
    }
}
```

不配置列时使用公共可读实例属性，标题默认为属性名；显式配置后只处理指定列，顺序为首次调用 `Column` 的顺序。导入属性要求公共 setter，实体要求公共无参构造函数。

导入根据表头匹配，忽略大小写，去掉文件表头两端空白；映射的每一列都必须存在。重复标题、缺失标题、损坏文件为文件级异常。字段转换和业务验证失败返回行错误，`Value` 为 null，后续行继续；完全空白行跳过。行号使用 Excel 原始行号。

`Required()` 检查原始值；非可空值类型即使未标注 Required，空值也会产生错误。可空类型允许空值。字符串保留原始空白。默认使用 `InvariantCulture`，可通过 `options.Culture` 调整文本转换。数值转换支持科学计数格式的浮点和 decimal；整数列要求整数文本。

自定义转换和业务校验：

```csharp
options.Column(x => x.Amount)
    .Title("金额")
    .ConvertUsing(raw => decimal.Parse(raw!.Replace("元", ""), options.Culture))
    .Validate(value => (decimal)value! >= 0 ? null : "金额不能小于零");
```

转换器返回值必须匹配目标属性类型。`Validate` 返回 null/空字符串表示通过，其他文本作为错误原因；转换器、校验器应执行本地转换，数据库匹配在调用方分批处理。

## 多表与模板

```csharp
using var output = File.Create("业务数据.xlsx");
using (var workbook = new ExcelWorkbookWriter(output))
{
    await workbook.WriteSheetAsync(orders, Configure, cancellationToken);
    await workbook.WriteSheetAsync(Array.Empty<Order>(), options =>
    {
        Configure(options);
        options.SheetName = "导入模板";
    }, cancellationToken);
} // 完成所有表后释放，才是完整 ZIP 文件
```

工作表依次写入，不支持并发。工作表名称不可重复，自动分表遇到重名时抛错。至少写一张表。导入用 `SheetName` 选择工作表，默认 `Sheet1`，不会自动合并分表。

## 类型与公式

- 支持字符串、基础数字、布尔、枚举、Guid、DateTime、DateOnly、TimeOnly、TimeSpan、DateTimeOffset 及可空类型。DateTime/DateOnly 写为日期序列；枚举和其他类型写为文本。
- 长单号、身份证、银行卡用字符串或 `AsText()`，避免 Excel 的约 15 位有效数字限制。`decimal` 写入为数值，Excel 显示和重新保存受其数值精度限制。
- DateTime 导出范围从 1900-01-01 起；不保存时区。导入识别常见内置和自定义日期格式，以及 1900/1904 日期系统。1900-02-29 返回错误。任意复杂条件格式不保证识别。
- 支持共享字符串、内联字符串和富文本的文本拼接，不保留字体等富文本样式。
- `FormulaMode` 默认 `CachedValue`，读取已有缓存，不计算公式；无缓存返回行错误。缓存可能过期。`FormulaText` 返回带 `=` 的公式文本，适合字符串属性；`Reject` 将公式记为行错误。共享公式依赖主单元格，文本模式不会展开从属公式。
- 导出字符串即使以 `=` 开头，也作为文本写入。第一版不提供公式写入 API。
- 支持 Excel `_xHHHH_` 文本转义、控制字符和原样文本转义序列。文本须为有效 Unicode。
- 不支持 `.xls`、加密文件、宏、图表、透视表、复杂模板编辑、Strict OOXML；仅处理标准 SpreadsheetML 数据工作表。

## 流、性能及限制

导出逐行读取数据并用 XmlWriter 直接写入 ZIP；不生成 DataTable 或全表 DOM。ZIP/XML 压缩和解析为同步操作，异步 API 用于消费异步数据源和复制不可定位输入，不表示所有文件 I/O 均异步。取消在读取行、转换列和复制输入时检查。

输出流可以不可定位。输入不可定位时，先写系统临时文件，再读取 ZIP，结束、异常或提前释放枚举器时删除临时文件。调用方负责释放枚举器；`await foreach` 自动处理。传入流始终由调用方释放。输出建议使用空流，从文件开头导入。

导入逐单元格解析，当前行、共享字符串表和受限的元数据会驻留内存；共享字符串超限直接拒绝，不提供磁盘索引模式。默认限制：

| 配置 | 默认值 |
| --- | --- |
| MaxInputBytes | 128 MiB |
| MaxUncompressedBytes | 256 MiB，所有 ZIP 条目总计 |
| MaxEntries | 2048 |
| MaxRows | 1,048,576，按工作表行号 |
| MaxColumns | 16,384，按列地址 |
| MaxCellLength | 32,767 字符 |
| MaxSharedStrings | 1,000,000 |
| MaxSharedStringCharacters | 16 Mi 字符 |

工作簿、关系、样式元数据各限制 4 Mi 字符。XML 禁用 DTD 和外部实体，工作簿关系不访问外部地址。可按已知文件规模调整 `options.Limits`；大规模导出后重新导入时应相应调整文件和解压限制。

```csharp
options.Limits.MaxInputBytes = 256L * 1024 * 1024;
options.Limits.MaxUncompressedBytes = 512L * 1024 * 1024;
options.Limits.MaxSharedStringCharacters = 32L * 1024 * 1024;
```

导出失败或取消后，输出可能包含部分数据，调用方应丢弃该文件；业务事务、分批保存、恢复和去重由调用方管理。无需 appsettings.json、DI 注册或数据库。

## 运行与验证

```powershell
dotnet run --project M.Simple.Excel.Sample -c Release -f net8.0
dotnet test M.Simple.Excel.Test/M.Simple.Excel.Test.csproj -c Release
```

测试项目的 MSTest 依赖仅用于测试，不进入运行时包。测试包含手工构造的独立 ZIP/XML 样例、关系路径、稀疏列、富文本、日期、错误、限制、非定位流和异步数据源。
