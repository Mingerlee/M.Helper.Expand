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

## 注入式调用和聚合导入

ASP.NET Core 项目注册包服务：

```csharp
builder.Services.AddSimpleExcel();
```

然后注入 `IExcel`。`ExcelImportAsync<T>` 会读取整个文件，返回 `ExcelImportData<T>`，其中 `Result` 仅包含文件解析和字段校验信息，`Datas` 是通过字段校验的 `List<T>`。数据库批次、重复数据和写入数量由调用方业务层管理：

```csharp
public sealed class OrderLogic(IExcel excel)
{
    public Task<ExcelImportData<OrderImport>> ReadAsync(Stream input, CancellationToken token) =>
        excel.ExcelImportAsync<OrderImport>(input, configure: o => o.ConfigureColumn(x => x.Remark).AsText(), token: token);
}
```

还提供 `FileInfo` 和文件路径重载：

```csharp
var fromFile = await excel.ExcelImportAsync<OrderImport>(new FileInfo(path), token: token);
var fromPath = await excel.ExcelImportAsync<OrderImport>(path, token: token);
```

该方法只负责文件解析、类型映射、特性校验和错误汇总，不执行数据库保存。`Datas` 可包含校验通过的行，即使 `Result.Status` 是 `ValidationFailed`；业务层应在结果成功后再保存。`IExcel.ImportAsync<T>` 仍保留逐行异步读取方式。

## 完整业务调用

### 默认使用：无需 Configure（1.0.0.3 起）

```csharp
using System.ComponentModel.DataAnnotations;
using M.Simple.Excel;

[ExcelSheetName("订单")]
public sealed class OrderImport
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
}

await Excel.ExportAsync(outputStream, orders);
await foreach (var row in Excel.ImportAsync<OrderImport>(inputStream))
{
    if (!row.IsValid) { /* 处理 row.Errors */ continue; }
    // 按批次保存 row.Value
}
```

导入和导出默认使用全部公共可读属性及其标题。工作表名优先使用调用方设置的 `SheetName`，其次读取类上的 `ExcelSheetName`（支持继承），未标注时为 `Sheet1`。字符串默认按文本写入，可保留长单号和前导零；默认列宽18，日期使用 `yyyy-mm-dd hh:mm:ss`，数字使用 General 格式。金额精度校验不会改变导出显示格式。

导入完成单元格类型转换后执行属性上的 DataAnnotations 校验，如 Required、MaxLength、StringLength、Range、RegularExpression；这些都是 .NET 自带类库，无第三方依赖。`ExcelDecimalScale` 针对 decimal 限制有效小数位（尾部零不计）；`ExcelDateRange` 针对 DateTime/DateOnly，支持起止日期，格式为 yyyy-MM-dd，包含结束日期全天，省略结束日期表示不限上界。空值由 Required 决定，非可空值类型空单元格仍为类型转换错误。

特性和显式 `.Validate(...)` 均保留，特性通过后继续执行业务校验。每个字段返回第一个错误。导出不执行导入校验，允许生成模板和错误样例。此处仅校验属性，不执行类级校验或 IValidatableObject，也不处理数据库关联验证。

### 特殊需求：可选配置覆盖

1.0.0.4 起，单独调整某列使用 `ConfigureColumn`，保留其他所有默认列及其校验。例如只将备注列宽改为120：

```csharp
await Excel.ExportAsync(outputStream, orders, options =>
{
    options.ConfigureColumn(x => x.Remark).Width(120);
});
```

`ConfigureColumn` 支持 Title、Width、Format、AsText、Required、ConvertUsing、Validate 等现有链式设置。只配置目标列，不改变默认列集合和列顺序；导入时也不会丢失其他字段或跳过其他字段校验。列宽仅影响导出显示。

`Column` 继续用于显式选择列，与 `ConfigureColumn` 分开：调用 Column 后只处理显式选择的列；ConfigureColumn 不会额外加入未选中的列。两种入口对同一属性共享设置，同一设置后调用的值生效。

```csharp
await Excel.ExportAsync(outputStream, orders, options =>
{
    options.SheetName = "本月订单"; // 覆盖 ExcelSheetName
    options.ConfigureColumn(x => x.OrderNo).Width(28);
    options.ConfigureColumn(x => x.Amount).Format("0.0000");
    options.ConfigureColumn(x => x.CreatedAt).Width(24);
});
```

沿用现有列选择行为：只要显式调用 Column，就只处理列出的属性，顺序为首次调用顺序；特性校验不会被该回调关闭。只调整工作表名、冻结表头等全局选项时，无需枚举列。默认路径完全不需要配置回调。

### 传统完整配置示例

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

`ExcelColumnTitleAttribute` 可以直接放在实体属性上，自动作为导入表头和导出表头：

```csharp
public sealed class Order
{
    [ExcelColumnTitle("订单号")]
    public string? OrderNo { get; set; }

    [ExcelColumnTitle("金额")]
    public decimal Amount { get; set; }
}

// 只配置格式、校验等其他选项，不必重复写 Title。
options.Column(x => x.OrderNo).AsText().Required();
options.Column(x => x.Amount).Format("0.0000");
```

特性支持继承属性。显式调用 `.Title("自定义标题")` 时优先级最高；没有特性时沿用属性名。标题重复会在导入或导出开始时抛出配置异常。未调用 `Column` 时，公共属性会自动作为列，仍然使用特性标题。

导入属性要求公共 setter，实体要求公共无参构造函数。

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

## Excel 数值精度兼容（1.0.0.5 起）

Excel 数值单元格以二进制浮点数存储，重新保存可能产生 12.345599999999999 这类序列化尾差。导入 decimal 时，数值单元格按 double 转 decimal 的约15位有效数字转换，再执行小数位校验；不会按 ExcelDecimalScale 指定的位数直接四舍五入。12.34567 仍不能通过4位小数校验。文本单元格按原始十进制文本解析，保持严格校验。超过 Excel 数值有效精度的业务金额应使用文本单元格。
