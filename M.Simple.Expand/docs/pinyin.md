# M.Simple.Pinyin 独立拼音包

`M.Simple.Pinyin 1.0.0.2` 面向 `netstandard2.0`，可在 .NET 8 和 .NET 10 使用。内嵌 44,366 个 Unicode 字符的拼音数据，无第三方运行时依赖，无需配置服务或联网下载词库。

## 安装与运行

可从 nuget.org 安装 `M.Simple.Pinyin 1.0.0.2`，也可在仓库根目录生成本地包并安装：

```powershell
dotnet pack M.Simple.Pinyin --configuration Release --output artifacts/packages
dotnet add YourApp.csproj package M.Simple.Pinyin --version 1.0.0.2 --source path/to/artifacts/packages
dotnet run --project M.Simple.Pinyin.Sample --framework net10.0 --configuration Release
```

## 使用

```csharp
using M.Simple.Pinyin; // 本次新增：独立拼音入口。

Console.WriteLine("中国".ToPinyin()); // zhongguo
Console.WriteLine("中国".ToPinyinInitials()); // zg
Console.WriteLine("重庆银行".ToPinyin()); // chongqingyinhang

var converter = new PinyinConverter(new PinyinOptions
{
    Separator = " ",
    Uppercase = true
}); // 本次新增：可复用实例，无需依赖注入配置。
Console.WriteLine(converter.ToPinyin("重庆银行A1")); // CHONG QING YIN HANGA1
Console.WriteLine(string.Join(",", converter.GetReadings('重'))); // 包含 zhong、chong 等。

var customerNames = new PinyinConverter(customPhrases: new Dictionary<string, string>
{
    ["单田芳"] = "shan tian fang"
}); // 本次新增：业务词典仅影响此实例。
var searchKey = customerNames.ToPinyin("单田芳"); // shantianfang
var initials = customerNames.ToInitials("单田芳"); // stf
```

## 规则与边界

- 默认小写、无声调、无分隔符，ü 写作 v。英文、数字、标点和未收录字符保留原文。
- 分隔符仅连接相邻的转换音节；原文非汉字不额外加空格，大写选项不改变原文英文。
- 常见词组按最长匹配，同长度自定义词组优先。可通过 `UsePhraseDictionary = false` 禁用内置词组。
- 自定义词典必须一字一音、空格分隔，键中的汉字须由单字表收录；自定义不改变 `GetReadings` 返回的内置读音。
- 文本 null 输入抛出 `ArgumentNullException`；空白原样保留。`GetReadings(string)` 要求恰好一个有效 Unicode 字符。
- 常见词组表范围有限，不提供任意上下文的人名识别、分词和语音变调。
- Unicode Unihan 单字数据的来源、固定版本、SHA-256 和两份授权全文均随包保留。

## 旧方法迁移

`M.Simple.Expand` 当前源码已移除 `ToPinYin`、`ToFirstPinyin` 和旧拼音依赖，调用方需要单独引用 `M.Simple.Pinyin`，全拼改用 `ToPinyin`，首字母改用 `ToPinyinInitials`。这是 4.0.0.1 的破坏性 API 变更；旧 `M.Helper.Expand` 暂未调整。旧方法通常输出大写，可设置 `Uppercase = true`；新旧词库首读音、词组和 null/空白行为不同，迁移前应核对现有搜索键。

源代码包 README 提供完整方法清单、输入约定和词库更新脚本。独立示例位于仓库根目录 `M.Simple.Pinyin.Sample`，同级测试项目在 .NET 8 / .NET 10 下验证字符表、全部内置词组、自定义规则和 Unicode 边界。
