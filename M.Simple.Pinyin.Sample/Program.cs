using M.Simple.Pinyin;

// 本次新增：独立拼音包，无需注册服务或下载运行时词库。
var converter = new PinyinConverter(new PinyinOptions { Separator = " ", Uppercase = true });
Console.WriteLine("中国".ToPinyin());
Console.WriteLine("中国".ToPinyinInitials());
Console.WriteLine(converter.ToPinyin("重庆银行A1"));
Console.WriteLine(string.Join(",", converter.GetReadings('重')));
Console.WriteLine("女绿略".ToPinyin());

// 本次新增：同一个名称可按业务约定指定读音，词典仅影响当前转换器。
var customerNames = new PinyinConverter(customPhrases: new Dictionary<string, string>
{
    ["单田芳"] = "shan tian fang"
});
var customer = new { Name = "单田芳", SearchKey = customerNames.ToPinyin("单田芳"), Initials = customerNames.ToInitials("单田芳") };
Console.WriteLine($"{customer.Name}: {customer.SearchKey}, {customer.Initials}");

if ("重庆银行".ToPinyin() != "chongqingyinhang" || customer.SearchKey != "shantianfang")
    throw new InvalidOperationException("Pinyin sample failed.");
