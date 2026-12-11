# M.Simple.Pinyin

离线汉字转拼音包。目标框架 `netstandard2.0`，无第三方运行时依赖，已提供 .NET 8 / .NET 10 测试与可运行示例。词典内嵌在程序集内，无需初始化、注册服务或联网下载。

当前版本 `1.0.0.2` 支持全拼、首字母、单字多读音、常见多音词组及自定义词典。默认小写、无分隔符、无声调，ü 使用 `v` 表示。单字词库覆盖 **44,366** 个 Unicode 字符，包含辅助平面汉字；常见词组表规模及范围见 `Data/phrases.tsv`。

## 本地安装与运行

当前源码可直接使用项目引用：

```powershell
dotnet add YourApp.csproj reference path/to/M.Simple.Pinyin/M.Simple.Pinyin.csproj
dotnet run --project M.Simple.Pinyin.Sample --framework net10.0 --configuration Release
dotnet test M.Simple.Pinyin.Test --configuration Release
```

也可在仓库根目录先生成本地 NuGet 包，再从该目录安装：

```powershell
dotnet pack M.Simple.Pinyin --configuration Release --output artifacts/packages
dotnet add YourApp.csproj package M.Simple.Pinyin --version 1.0.0.2 --source path/to/artifacts/packages
```

## 方法清单

| API | 用途 |
|---|---|
| `text.ToPinyin(options?)` | 全拼快捷入口 |
| `text.ToPinyinInitials(options?)` | 首字母快捷入口 |
| `converter.ToPinyin(text)` | 使用实例的配置及词典生成全拼 |
| `converter.ToInitials(text)` | 使用实例的配置及词典生成首字母 |
| `converter.GetReadings(char)` | 查询一个 BMP 字符的全部不同无声调读音 |
| `converter.GetReadings(string)` | 查询一个 Unicode 字符的读音，包括辅助平面汉字 |
| `PinyinConverter.Default` | 可跨线程复用的默认转换器 |
| `PinyinConverter.SupportedCharacterCount` | 内置单字词典覆盖数量 |

## 基本调用

```csharp
using M.Simple.Pinyin;

Console.WriteLine("中国".ToPinyin());                 // zhongguo
Console.WriteLine("中国".ToPinyinInitials());         // zg
Console.WriteLine("重庆银行".ToPinyin());             // chongqingyinhang
Console.WriteLine("音乐快乐".ToPinyin());             // yinyuekuaile
Console.WriteLine("女绿略".ToPinyin());               // nvlvlve
Console.WriteLine("中国A1🙂".ToPinyin());             // zhongguoA1🙂
Console.WriteLine("𠮷".ToPinyin());                   // ji

var readings = PinyinConverter.Default.GetReadings('重');
// 包含 zhong、chong 等读音；同一拼音不同声调已合并，列表只读。
var supplementaryReadings = PinyinConverter.Default.GetReadings("𠮷");
```

## 分隔符、大小写和词组开关

```csharp
var converter = new PinyinConverter(new PinyinOptions
{
    Separator = " ",
    Uppercase = true,
    UsePhraseDictionary = true
});

Console.WriteLine(converter.ToPinyin("重庆银行A1")); // CHONG QING YIN HANGA1
Console.WriteLine(converter.ToInitials("重庆银行A1")); // C Q Y HA1
```

分隔符仅放在连续转换的拼音音节之间，英文、数字、标点、空白和未收录字符保持原样并中断音节连接。例如 `中A国` 用空格分隔时得到 `zhongAguo`。大写选项仅改变转换得到的拼音，不修改原文英文。

`UsePhraseDictionary = false` 可禁用内置词组，逐字使用词典首读音；自定义词典仍然生效。`GetReadings` 始终返回内置单字读音，忽略输出格式与词组配置。

## 业务使用：客户搜索字段和人名自定义读音

转换器在构造时复制配置和自定义词典；可以作为只读实例复用，不会改变默认转换器或其他业务的读音。

```csharp
using M.Simple.Pinyin;

var customerNames = new PinyinConverter(customPhrases: new Dictionary<string, string>
{
    ["单田芳"] = "shan tian fang",
    ["曾国藩"] = "zeng guo fan"
});

var name = "单田芳";
var customer = new
{
    Name = name,
    SearchPinyin = customerNames.ToPinyin(name), // shantianfang
    SearchInitials = customerNames.ToInitials(name) // stf
};
```

自定义项的键必须由内置词库收录的汉字组成；值为一字一音、空格分隔的 `a-z` 无声调拼音（可输入大写，ü 写成 `v`）。数量不符、声调符号、数字声调、空键、空值及非汉字键会在构造时抛出 `ArgumentException`。

匹配从左向右进行，采用**最长词组优先**，同长度时自定义项覆盖内置项。例如自定义单字 `重` 不会覆盖更长的内置词组 `重量`；如需覆盖该词，请添加完整词组，或关闭内置词组匹配。首版不提供全句分词、人名自动识别、儿化和语音变调，也不保证任意上下文的多音字都准确。

## 输入约定

- `ToPinyin` / `ToInitials` 的 null 输入抛出 `ArgumentNullException`；空字符串返回空，空白原样保留。
- 未收录字符、英文、数字、标点、emoji 及无效单独代理项在文本转换中原样保留。
- `GetReadings(string)` 要求恰好一个有效 Unicode 字符，否则抛出 `ArgumentException`；null 抛出 `ArgumentNullException`。
- `GetReadings` 查询未知字符返回空列表，`char` 单独代理项也返回空列表。
- 单字首读音以固定版本 Unihan `kMandarin` 为主，不等于在任意词组、人名中的正确读音。

## 从旧拼音依赖迁移

`M.Simple.Expand` 当前源码已移除 `ToPinYin`、`ToFirstPinyin` 和旧拼音依赖，调用方必须单独引用本包并改用新入口；这是 4.0.0.1 的破坏性 API 变更。旧 `M.Helper.Expand` 暂未调整。对应方法如下：

| 旧入口 | 新入口 |
|---|---|
| `GetFirstPinyin` / `ToFirstPinyin` | `ToPinyinInitials` 或 `converter.ToInitials` |
| `ConvertToPinYin` / `ToPinYin` | `ToPinyin` 或 `converter.ToPinyin` |
| `ChineseChar.Pinyins` | `converter.GetReadings`（无声调、无 null 填充） |

旧方法通常输出大写，新包默认小写；迁移时可设置 `Uppercase = true`。新词库的首读音顺序、覆盖范围、词组行为、null/空白处理与旧库不保证完全相同，尤其不要直接用新结果覆盖既有排序键或唯一键。新包不提供旧 `ChineseChar` 的二进制兼容层。

## 数据与维护

词库授权、固定上游提交及处理规则见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。随 NuGet 包保留两份授权全文和来源清单；单字表使用 Unicode Unihan 来源，不使用 CC-CEDICT。常见词组由本项目维护。

只有主动更新词库时才需要联网：

```powershell
pwsh -File M.Simple.Pinyin/tools/Build-Dictionary.ps1
dotnet test M.Simple.Pinyin.Test --configuration Release
```

脚本固定上游提交并记录源文件与输出文件的 SHA-256；常规构建、安装和运行均使用已提交的内嵌词库。测试同时校验单字表格式、全部内置词组读音和 Unicode 边界。
