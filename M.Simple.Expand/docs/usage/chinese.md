# 中文与拼音

中文日期与农历使用 M.Simple.Expand / .NET 8；拼音、首字母直接使用独立 M.Simple.Pinyin。当前源码已移除旧拼音扩展，调用方需单独引用新包；综合示例已添加项目引用。

## 可运行示例

```powershell
dotnet run --project docs/samples/M.Simple.Expand.Samples.csproj --configuration Release -- chinese
```

```csharp
using M.Simple.Expand;
using M.Simple.Pinyin; // 本次新增：拼音改为独立包。

static partial class Demo
{
    public static void Chinese()
    {
        Console.WriteLine("中国".ToPinyin());
        Console.WriteLine("中国".ToPinyinInitials());
        Console.WriteLine(new DateTime(2026, 11, 11).ToChineseDateString());
        Console.WriteLine(new DateTime(2026, 11, 11).ToLunarCalendarDate());
        Check("中国".ToPinyin() == "zhongguo", "独立包全拼转换");
        Check("中国".ToPinyinInitials() == "zg", "独立包首字母转换");
    }
}
```

示例与其他文件共享 Demo.Check 和辅助模型；完整上下文见[示例项目](../samples/README.md)。

## 使用规则与边界

- 拼音由独立 M.Simple.Pinyin 提供；ToPinyin 返回全拼，ToPinyinInitials 返回首字母，默认小写。完整安装、配置和自定义词典见[独立拼音包](../pinyin.md)。多音字词组覆盖范围有限，不等同于人名或地名语义识别。

- ToChineseDateString、ToChineseDateTimeString 提供中文日期显示，ToLunarCalendarDate 调用 ChineseCalendarHelper。

- 农历辅助实现存在日期范围边界，超出支持区间时可能异常。示例固定使用 2026-11-11，不依赖运行当天。

## API 查询

[API 与源码索引](../api.md)列出实际声明及 XML 注释。
