# M.Simple.Excel 示例

仓库根目录运行：

```powershell
dotnet run --project M.Simple.Excel.Sample -c Release -f net8.0
dotnet run --project M.Simple.Excel.Sample -c Release -f net10.0
```

默认生成 `artifacts/excel-sample/订单.xlsx`，包含订单和空白导入模板两张表。也可以在命令最后添加 `-- D:/temp/excel-demo` 指定输出目录。

示例实际执行异步数据源导出、订单导入、长单号保留、金额和日期格式、必填与金额校验。断言失败时以异常退出。无需 Excel、数据库、配置文件和第三方运行时依赖。

示例实体使用 `[ExcelSheetName("订单")]`、`[ExcelColumnTitle]` 和 DataAnnotations 校验，默认导入导出均不传 Configure。只有额外生成“导入模板”工作表时使用回调覆盖工作表名。未标注 ExcelSheetName 时默认使用 Sheet1。

另生成“特殊列示例”工作表，使用 `ConfigureColumn(x => x.OrderNo).Width(120)` 单独调整列宽，保留其他所有默认列。
