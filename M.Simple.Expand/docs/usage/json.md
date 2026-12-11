# JSON 序列化

适用 M.Simple.Expand 4.0.0.1 / .NET 8，命名空间 `M.Simple.Expand`。四个转换器用于 System.Text.Json。

## MVC 配置

```csharp
using M.Simple.Expand; // 本次新增：JSON 转换器。

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers().AddJsonOptions(options =>
{
    // 本次新增：按业务需要选择转换器，全局注册会影响所有对应类型属性。
    options.JsonSerializerOptions.Converters.Add(new LongToStringConverter());
    options.JsonSerializerOptions.Converters.Add(new NullableLongToStringConverter());
    options.JsonSerializerOptions.Converters.Add(new SysTextDecimalConverter());
    options.JsonSerializerOptions.Converters.Add(new SysTextDateFormatConverter());
});
var app = builder.Build();
app.MapControllers();
app.Run();
```

Minimal API 使用 `builder.Services.ConfigureHttpJsonOptions(...)` 配置其 `SerializerOptions`；MVC 的 AddJsonOptions 不会配置 Minimal API。无需额外 appsettings.json 配置。

## 业务调用与实际输出

```csharp
using System.Text.Json;
using M.Simple.Expand;

var options = new JsonSerializerOptions();
options.Converters.Add(new LongToStringConverter());
options.Converters.Add(new NullableLongToStringConverter());
options.Converters.Add(new SysTextDecimalConverter());
options.Converters.Add(new SysTextDateFormatConverter());

var order = new
{
    Id = 9007199254740993L,
    ParentId = (long?)null,
    Amount = 12.345m,
    Date = (DateTime?)new DateTime(2026, 12, 4)
};
string json = JsonSerializer.Serialize(order, options);
```

```json
{"Id":"9007199254740993","ParentId":null,"Amount":12.34,"Date":"2026/12/04"}
```

大整数作为字符串传给浏览器，前端应保留字符串，转回 JavaScript Number 仍可能丢失精度。金额读取支持数字和数字字符串，读取时保留原精度，写出时按中点取偶保留两位。日期转换器适用于 DateTime?，输出仅包含日期，时间部分会丢失，null 输出空字符串。

## 输入约定

| 转换器 | 输入与异常 |
|---|---|
| LongToStringConverter | 数字或整数字符串；null 和无效字符串读作 0，越界数字及不支持的类型抛 JsonException |
| NullableLongToStringConverter | 数字或整数字符串；null 和无效字符串读作 null，越界数字及不支持的类型抛 JsonException |
| SysTextDecimalConverter | 数字或数字字符串，按 InvariantCulture 读取；无效内容抛 JsonException |
| SysTextDateFormatConverter | 可解析日期字符串读作 DateTime?，null、无效日期和非字符串值读作 null |

## 运行验证

在 M.Simple.Expand 目录运行：

```powershell
dotnet run --project docs/samples/M.Simple.Expand.Samples.csproj --configuration Release -- json
```

[完整示例源码](../samples/Json.cs.txt)包含序列化、反序列化、大整数精度、金额舍入和空值的断言；[实际运行结果](../sample-output.md)由站点构建脚本生成。
