# API 与源码索引

本页根据当前构建程序集反射和编译器 XML 文档生成，仅列出导出的公共类型及其声明的公共成员。继承成员和 internal 辅助类型不列入；属性访问器合并为属性。

签名中的 Int32、String 等为 CLR 类型名称，泛型参数用反引号或方括号表示。用途描述来自原始 XML 注释；行为差异和边界以功能手册为准。

## M.Simple.Expand.AppSetting

M.Simple.Expand扩展 配置文件读取辅助类

### ConfigExist

```text
Boolean ConfigExist(System.String)
```

M.Simple.Expand扩展节点是否存在

### GetConfig

```text
System.String GetConfig(System.String)
```

M.Simple.Expand扩展读取配置文件value

- name：eg:ConnectionStrings:DefaultConnection

### GetConfigBoolean

```text
Boolean GetConfigBoolean(System.String)
```

M.Simple.Expand扩展bool

### GetConfigInt32

```text
Int32 GetConfigInt32(System.String)
```

M.Simple.Expand扩展Int32

### GetConfigSection

```text
T GetConfigSection[T](System.String)
```

M.Simple.Expand扩展获取节点下所有内容

## M.Simple.Expand.Attributes.BetweenValue

M.Simple.Expand扩展两者之间

### BetweenValue

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### IsEqualMaxValue

```text
Boolean IsEqualMaxValue
```

是否可以等于最大值

### IsEqualMinValue

```text
Boolean IsEqualMinValue
```

是否可以等于最小值

### MaxValue

```text
Int32 MaxValue
```

最大值

### MinValue

```text
Int32 MinValue
```

最小值

## M.Simple.Expand.Attributes.CompareValueAttribute

M.Simple.Expand扩展需要对比的属性

### CompareValueAttribute

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

## M.Simple.Expand.Attributes.GreaterThanMinValue

M.Simple.Expand扩展大于最小值

### GreaterThanMinValue

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### IsEqualMinValue

```text
Boolean IsEqualMinValue
```

是否可以等于最小值

### MinValue

```text
Int32 MinValue
```

最小值

## M.Simple.Expand.Attributes.IsDateTime

M.Simple.Expand扩展验证是否为日期格式

### IsDateTime

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

## M.Simple.Expand.Attributes.IsEmail

M.Simple.Expand扩展验证是否为电子邮件格式：test@example.com

### IsEmail

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

## M.Simple.Expand.Attributes.IsIDcard

M.Simple.Expand扩展验证是否为身份证号码格式：11010120250101223X

### IsIDcard

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

## M.Simple.Expand.Attributes.IsInt

M.Simple.Expand扩展验证是否为Int类型

### IsInt

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

## M.Simple.Expand.Attributes.IsMobile

M.Simple.Expand扩展验证是否为手机号码格式：18888888888

### IsMobile

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

## M.Simple.Expand.Attributes.IsTelephone

M.Simple.Expand扩展验证是否为电话号码格式：010-12345678

### IsTelephone

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

## M.Simple.Expand.Attributes.IsUrl

M.Simple.Expand扩展验证是否为网址格式：https://www.baidu.com

### IsUrl

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

## M.Simple.Expand.Attributes.LessThanMaxValue

M.Simple.Expand扩展小于最大值

### LessThanMaxValue

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### IsEqualMaxValue

```text
Boolean IsEqualMaxValue
```

是否可以等于最大值

### MaxValue

```text
Int32 MaxValue
```

最大值

## M.Simple.Expand.Attributes.ModifyValueAttribute

M.Simple.Expand扩展需要修改的属性

- flidName：属性名称

### ModifyValueAttribute

```text
Void .ctor(System.String)
```

M.Simple.Expand扩展需要修改的属性

- flidName：属性名称

### FlidName

```text
System.String FlidName
```

字段名称

## M.Simple.Expand.Attributes.Password

M.Simple.Expand扩展验证密码格式：必须包含字母(大写或者小写)、数字和特殊符号，长度8~20

### Password

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

## M.Simple.Expand.Attributes.RegexMatch

M.Simple.Expand扩展正则表达式验证

### RegexMatch

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### RegexStr

```text
System.String RegexStr
```

正则字符串

## M.Simple.Expand.Attributes.UserId

M.Simple.Expand扩展验证用户名格式：A123456_B必须以字母开头，长度为4~19，可以包含字母、数字和_

### UserId

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

## M.Simple.Expand.Enums.DiffMonthWayEnum

### value__

```text
Int32 value__
```

重载或注释详情请对照功能手册与源码。

### 简单

```text
M.Simple.Expand.Enums.DiffMonthWayEnum 简单
```

自然月差，忽略日；方向为结束日期减开始日期

### 精确

```text
M.Simple.Expand.Enums.DiffMonthWayEnum 精确
```

完整月差，按较早日期AddMonths确定边界，缺失对应日时取月末

### 跨月

```text
M.Simple.Expand.Enums.DiffMonthWayEnum 跨月
```

跨过的自然月边界数；同月为0，与简单模式一致

## M.Simple.Expand.Enums.FormatMoneyEnum

M.Simple.Expand扩展金额格式化枚举

### C0

```text
M.Simple.Expand.Enums.FormatMoneyEnum C0
```

eg:10000000.51=>10,000,001eg:10000000.49=>10,000,000

### C0_en_US

```text
M.Simple.Expand.Enums.FormatMoneyEnum C0_en_US
```

eg:10000000.51=>$10,000,001eg:10000000.49=>$10,000,000

### C0_zh_CN

```text
M.Simple.Expand.Enums.FormatMoneyEnum C0_zh_CN
```

eg:10000000.51=>￥10,000,001eg:10000000.49=>￥10,000,000

### C1

```text
M.Simple.Expand.Enums.FormatMoneyEnum C1
```

eg:10000000.51=>10,000,000.5eg:10000000.49=>10,000,000.5

### C1_en_US

```text
M.Simple.Expand.Enums.FormatMoneyEnum C1_en_US
```

eg:10000000.51=>$10,000,000.5eg:10000000.49=>$10,000,000.5

### C1_zh_CN

```text
M.Simple.Expand.Enums.FormatMoneyEnum C1_zh_CN
```

eg:10000000.51=>￥10,000,000.5eg:10000000.49=>￥10,000,000.5

### C2

```text
M.Simple.Expand.Enums.FormatMoneyEnum C2
```

eg:10000000.515=>10,000,000.52eg:10000000.511=>10,000,000.51

### C2_en_US

```text
M.Simple.Expand.Enums.FormatMoneyEnum C2_en_US
```

eg:10000000.515=>$10,000,000.52eg:10000000.511=>$10,000,000.51

### C2_zh_CN

```text
M.Simple.Expand.Enums.FormatMoneyEnum C2_zh_CN
```

eg:10000000.515=>￥10,000,000.52eg:10000000.511=>￥10,000,000.51

### C3

```text
M.Simple.Expand.Enums.FormatMoneyEnum C3
```

eg:10000000.5151=>10,000,000.515eg:10000000.5155=>10,000,000.516

### C3_en_US

```text
M.Simple.Expand.Enums.FormatMoneyEnum C3_en_US
```

eg:10000000.5151=>$10,000,000.515eg:10000000.5155=>$10,000,000.516

### C3_zh_CN

```text
M.Simple.Expand.Enums.FormatMoneyEnum C3_zh_CN
```

eg:10000000.5151=>￥10,000,000.515eg:10000000.5155=>￥10,000,000.516

### C4

```text
M.Simple.Expand.Enums.FormatMoneyEnum C4
```

eg:10000000.51515=>10,000,000.5152eg:10000000.51511=>10,000,000.5151

### C4_en_US

```text
M.Simple.Expand.Enums.FormatMoneyEnum C4_en_US
```

eg:10000000.51515=>$10,000,000.5152eg:10000000.51511=>$10,000,000.5151

### C4_zh_CN

```text
M.Simple.Expand.Enums.FormatMoneyEnum C4_zh_CN
```

eg:10000000.51515=>￥10,000,000.5152eg:10000000.51511=>￥10,000,000.5151

### value__

```text
Int32 value__
```

重载或注释详情请对照功能手册与源码。

## M.Simple.Expand.Enums.LanguageEnum

M.Simple.Expand扩展语言

### en_US

```text
M.Simple.Expand.Enums.LanguageEnum en_US
```

英文

### value__

```text
Int32 value__
```

重载或注释详情请对照功能手册与源码。

### zh_CN

```text
M.Simple.Expand.Enums.LanguageEnum zh_CN
```

中文

## M.Simple.Expand.Extensions

### AddJsonFileWithBasePath

```text
Microsoft.Extensions.Configuration.IConfigurationBuilder AddJsonFileWithBasePath(Microsoft.Extensions.Configuration.IConfigurationBuilder, System.String, Boolean, Boolean)
```

M.Simple.Expand扩展自定义 AddJsonFile 重载，自动使用已设置的基础路径

### AesDecrypt

```text
System.String AesDecrypt(System.String, Byte[], Byte[])
```

重载或注释详情请对照功能手册与源码。

### AesDecrypt

```text
System.String AesDecrypt(System.String, System.String, System.String)
```

重载或注释详情请对照功能手册与源码。

### AesEncrypt

```text
M.Simple.Expand.Models.AESEncryptResultModel AesEncrypt(System.String)
```

重载或注释详情请对照功能手册与源码。

### AesEncrypt

```text
System.String AesEncrypt(System.String, Byte[], Byte[])
```

重载或注释详情请对照功能手册与源码。

### AesEncrypt

```text
System.String AesEncrypt(System.String, System.String, System.String)
```

重载或注释详情请对照功能手册与源码。

### ByProperty

```text
System.Collections.Generic.IEqualityComparer`1[T] ByProperty[T,TKey](T, System.Func`2[T,TKey], System.Collections.Generic.IEqualityComparer`1[TKey])
```

创建按属性比较的比较器

### CalculateAge

```text
Int32 CalculateAge(System.DateTime)
```

M.Simple.Expand扩展依据出生日期计算年龄

### CamelToUnderline

```text
System.String CamelToUnderline(System.String)
```

M.Simple.Expand扩展驼峰命名转下划线命名（如：userName → user_name）

### CeilingSpecial

```text
System.Decimal CeilingSpecial(System.Decimal, Int32)
```

按规则向上取整：保留两位小数，第三位及以后向上进一 212.0001 → 212.00 212.001 → 212.01 212.000 → 212.00

### CompareModel

```text
System.Collections.Generic.List`1[M.Simple.Expand.Models.ComparesResults] CompareModel[T](T, T, Boolean)
```

M.Simple.Expand扩展 比较两个实体值是否有修改过，返回修改结果集合

- newModel：新实体

- oldModel：对比的旧实体

- isAttr：是否只比较有CompareValueAttribute特性标记的属性

返回：修改结果集合

### ContainsAll

```text
Boolean ContainsAll(System.String, System.StringComparison, System.String[])
```

重载或注释详情请对照功能手册与源码。

### ContainsAll

```text
Boolean ContainsAll(System.String, System.String[])
```

重载或注释详情请对照功能手册与源码。

### ContainsAny

```text
Boolean ContainsAny(System.String, System.StringComparison, System.String[])
```

重载或注释详情请对照功能手册与源码。

### ContainsAny

```text
Boolean ContainsAny(System.String, System.String[])
```

重载或注释详情请对照功能手册与源码。

### CreateByProperty

```text
System.Collections.Generic.IEqualityComparer`1[T] CreateByProperty[T,TKey](System.Func`2[T,TKey], System.Collections.Generic.IEqualityComparer`1[TKey])
```

创建按属性比较的比较器

### DefaultEmpty

```text
System.Collections.Generic.IEnumerable`1[T] DefaultEmpty[T](System.Collections.Generic.IEnumerable`1[T])
```

M.Simple.Expand扩展如果集合为 null，返回空集合（避免空引用异常）

### DiffDays

```text
Int32 DiffDays(System.DateTime, System.DateTime, Boolean)
```

M.Simple.Expand扩展 计算日期差

- endTime：结束日期

- includeToday：是否包含当天

返回：天

### DiffMonth

```text
Int32 DiffMonth(System.DateTime, System.DateTime, M.Simple.Expand.Enums.DiffMonthWayEnum)
```

M.Simple.Expand扩展 计算月份差

- startTime：开始日期，忽略时分秒

- endTime：结束日期，忽略时分秒

- diffMonthWay：计算方式：简单、精确、跨月

返回：有符号的月份差

### ExceptItem

```text
System.Collections.Generic.IEnumerable`1[T] ExceptItem[T](System.Collections.Generic.IEnumerable`1[T], T, System.Collections.Generic.IEqualityComparer`1[T])
```

M.Simple.Expand扩展排除指定元素

### ExceptItems

```text
System.Collections.Generic.IEnumerable`1[T] ExceptItems[T](System.Collections.Generic.IEnumerable`1[T], System.Collections.Generic.IEnumerable`1[T], System.Collections.Generic.IEqualityComparer`1[T])
```

M.Simple.Expand扩展排除指定的多个元素（支持自定义相等比较）

- source：源集合

- itemsToExclude：要排除的元素集合

- comparer：自定义相等比较器

### FirstDayOfWeek

```text
System.DateTime FirstDayOfWeek(System.DateTime)
```

M.Simple.Expand扩展取本周的第一天（周一）

### FirstLetterToUpper

```text
System.String FirstLetterToUpper(System.String)
```

M.Simple.Expand扩展首字母大写

### Flatten

```text
System.Collections.Generic.IEnumerable`1[T] Flatten[T](System.Collections.Generic.IEnumerable`1[System.Collections.Generic.IEnumerable`1[T]])
```

M.Simple.Expand扩展扁平化嵌套集合

### GetAttribute

```text
TAttribute GetAttribute[TAttribute](System.Reflection.MemberInfo, Boolean)
```

读取单个特性；无特性时返回 null，重复特性仍由框架报告歧义。

### GetAttributeOfType

```text
T GetAttributeOfType[T](System.Enum)
```

M.Simple.Expand扩展直接获取特性

### GetAttributes

```text
System.Collections.Generic.IReadOnlyList`1[TAttribute] GetAttributes[TAttribute](System.Reflection.MemberInfo, Boolean)
```

读取特性列表；继承和 AllowMultiple 规则沿用框架行为。

### GetDate

```text
System.DateTime GetDate(System.Nullable`1[System.DateTime], System.Nullable`1[System.DateTime])
```

M.Simple.Expand扩展获取日期（不含时分秒）

- defaultDateTime：默认日期

### GetDescription

```text
System.String GetDescription(System.Enum)
```

M.Simple.Expand扩展获取枚举值的描述信息

- source：枚举值

### GetDisplayDescription

```text
System.String GetDisplayDescription(System.Enum)
```

M.Simple.Expand扩展获取特性 (DisplayAttribute) 的说明(Description)

返回：如果未使用该特性，则返回枚举的名称

### GetDisplayName

```text
System.String GetDisplayName(System.Enum)
```

M.Simple.Expand扩展 获取特性 (DisplayAttribute) 的名称(Name)

返回：如果未使用该特性，则返回枚举的名称

### GetEMailAddressArray

```text
System.String[] GetEMailAddressArray(System.String)
```

M.Simple.Expand扩展拆分邮件地址

### GetEncryptSecret

```text
System.String GetEncryptSecret(System.Guid)
```

M.Simple.Expand扩展随机秘钥(Guid)

### GetFieldOrNull

```text
System.Reflection.FieldInfo GetFieldOrNull(System.Type, System.String, System.Reflection.BindingFlags)
```

按名称获取公开实例字段；找不到时返回 null。

### GetFirstDayOfMonth

```text
System.DateTime GetFirstDayOfMonth(System.DateTime)
```

M.Simple.Expand扩展 获取当月第一天

### GetGenericBaseType

```text
System.Type GetGenericBaseType(System.Type, System.Type)
```

返回类型自身或其基类中匹配泛型定义的构造类型；找不到时返回 null。

### GetGenericInterfaces

```text
System.Collections.Generic.IReadOnlyList`1[System.Type] GetGenericInterfaces(System.Type, System.Type)
```

返回匹配泛型接口定义的全部接口（包括自身），保留同一接口定义的不同构造类型。

### GetImplementations

```text
System.Collections.Generic.IReadOnlyList`1[System.Type] GetImplementations[TContract](System.Reflection.Assembly)
```

查找程序集中的公开、非抽象且非开放泛型的接口实现类型。

### GetLastDayOfMonth

```text
System.DateTime GetLastDayOfMonth(System.DateTime)
```

M.Simple.Expand扩展 获取当月最后一天

### GetListHashCode

```text
Int32 GetListHashCode(System.Collections.Generic.IEnumerable`1[System.Int32])
```

重载或注释详情请对照功能手册与源码。

### GetListHashCode

```text
Int32 GetListHashCode(System.Collections.Generic.IEnumerable`1[System.Nullable`1[System.Int32]])
```

重载或注释详情请对照功能手册与源码。

### GetListHashCode

```text
Int32 GetListHashCode(System.Collections.Generic.IEnumerable`1[System.String])
```

重载或注释详情请对照功能手册与源码。

### GetListHashCode

```text
Int32 GetListHashCode(System.Collections.Generic.IList`1[System.Int32])
```

重载或注释详情请对照功能手册与源码。

### GetListHashCode

```text
Int32 GetListHashCode(System.Collections.Generic.IList`1[System.Nullable`1[System.Int32]])
```

重载或注释详情请对照功能手册与源码。

### GetListHashCode

```text
Int32 GetListHashCode(System.Collections.Generic.IList`1[System.String])
```

重载或注释详情请对照功能手册与源码。

### GetLoadableTypes

```text
System.Collections.Generic.IReadOnlyList`1[System.Type] GetLoadableTypes(System.Reflection.Assembly)
```

获取程序集成功加载的类型；部分类型加载失败时保留其余可用类型。

### GetMemberDisplayName

```text
System.String GetMemberDisplayName(System.Reflection.MemberInfo)
```

获取 Display.Name、DisplayName、Description，均未提供时返回成员名称。

### GetMethodOrNull

```text
System.Reflection.MethodInfo GetMethodOrNull(System.Type, System.String, System.Type[], System.Reflection.BindingFlags)
```

按名称和参数类型精确获取方法，避免重载造成歧义。

### GetNextGuid

```text
System.Guid GetNextGuid(System.Guid)
```

M.Simple.Expand扩展获取Guid

### GetNoHyphenString

```text
System.String GetNoHyphenString(System.Guid)
```

M.Simple.Expand扩展转换为无横线的GUID字符串

### GetNonNullableType

```text
System.Type GetNonNullableType(System.Type)
```

Nullable<T> 返回 T，其余类型返回自身。

### GetPropertyOrNull

```text
System.Reflection.PropertyInfo GetPropertyOrNull(System.Type, System.String, System.Reflection.BindingFlags)
```

按名称获取公开实例属性；找不到时返回 null。

### GetPropertyValue

```text
T GetPropertyValue[T](System.Object, System.String)
```

按名称读取公开实例属性；不存在或不可读时抛出 MissingMemberException。

### GetRealLength

```text
Int32 GetRealLength(System.String)
```

M.Simple.Expand扩展获取字节长度

### GetStringValue

```text
System.String GetStringValue(System.Reflection.PropertyInfo, System.Object)
```

M.Simple.Expand扩展获取属性的值

### GetValue

```text
TValue GetValue[TKey,TValue](System.Collections.Generic.Dictionary`2[TKey,TValue], TKey)
```

M.Simple.Expand扩展获取Value值

### GetValueOrDefault

```text
System.String GetValueOrDefault(System.String, System.String)
```

M.Simple.Expand扩展自身值为null或者空字符，则取默认值

### GroupBySelectFirst

```text
System.Collections.Generic.IEnumerable`1[T] GroupBySelectFirst[T,TKey](System.Collections.Generic.IEnumerable`1[T], System.Func`2[T,TKey])
```

M.Simple.Expand扩展分组后取每组的第一条数据

### GroupByThenSortTakeFirst

```text
System.Collections.Generic.IEnumerable`1[T] GroupByThenSortTakeFirst[T,TGroupKey,TSortKey](System.Collections.Generic.IEnumerable`1[T], System.Func`2[T,TGroupKey], System.Func`2[T,TSortKey], Boolean)
```

M.Simple.Expand扩展分组后排序，取每组排序后的第一条数据

- source：源集合

- groupKeySelector：分组字段选择器（按什么分组）

- sortKeySelector：排序字段选择器（分组内按什么排序）

- isDescending：是否降序排序（默认true）

返回：每组排序后的第一条数据组成的集合

### HasAtLeast

```text
Boolean HasAtLeast[T](System.Collections.Generic.IEnumerable`1[T], Int32)
```

M.Simple.Expand扩展判断集合长度是否 >= 指定值（无需全遍历，性能优化）

### IsModify

```text
Boolean IsModify[T](T, T, Boolean)
```

M.Simple.Expand扩展比较两个实体值是否有修改过

- compareModel：对比的model实体

- isAttr：是否有CompareValueAttribute特性标记

返回：有修改返回true，否则返回false

### IsNullOrEmpty

```text
Boolean IsNullOrEmpty(System.Data.DataTable)
```

M.Simple.Expand扩展是否为NULL或者为空

### IsNullOrEmpty

```text
Boolean IsNullOrEmpty[T](System.Collections.Generic.IEnumerable`1[T])
```

M.Simple.Expand扩展安全判断集合是否为空（null/无元素）

### IsNullOrEmptyOrWhiteSpace

```text
Boolean IsNullOrEmptyOrWhiteSpace(System.String)
```

M.Simple.Expand扩展判断字符串是否为 null/空/空白字符

### IsNullableType

```text
Boolean IsNullableType(System.Type)
```

判断是否为 Nullable<T>；无法判断引用类型的可空注解。

### IsOverlap

```text
Boolean IsOverlap(System.Collections.Generic.List`1[M.Simple.Expand.Models.DatePeriod])
```

重载或注释详情请对照功能手册与源码。

### IsOverlap

```text
Boolean IsOverlap(System.Collections.Generic.List`1[M.Simple.Expand.Models.DateTimePeriod])
```

重载或注释详情请对照功能手册与源码。

### IsPublicReadable

```text
Boolean IsPublicReadable(System.Reflection.PropertyInfo)
```

是否为公开可读的非静态、非索引属性。

### IsPublicWritable

```text
Boolean IsPublicWritable(System.Reflection.PropertyInfo)
```

是否为公开可写的非静态、非索引属性；不表示业务上允许修改。

### IsSimpleType

```text
Boolean IsSimpleType(System.Type)
```

判断类型是否为常见标量类型；可空类型按其底层类型判断。

### IsToday

```text
Boolean IsToday(System.DateTime)
```

M.Simple.Expand扩展 判断是否为今天

### IsTomorrow

```text
Boolean IsTomorrow(System.DateTime)
```

M.Simple.Expand扩展 判断是否为明天

### IsWeekend

```text
Boolean IsWeekend(System.DateTime)
```

M.Simple.Expand扩展 判断是否为周末（周六/周日）

### IsWorkday

```text
Boolean IsWorkday(System.DateTime)
```

M.Simple.Expand扩展判断是否为工作日（周一至周五）

### IsYesterday

```text
Boolean IsYesterday(System.DateTime)
```

M.Simple.Expand扩展 判断是否为昨天

### LastDayOfWeek

```text
System.DateTime LastDayOfWeek(System.DateTime)
```

M.Simple.Expand扩展取本周的最后一天（周日）

### MD5Encrypt

```text
System.String MD5Encrypt(System.String)
```

M.Simple.Expand扩展历史MD5摘要（不可逆，非加密），保留原协议；可使用Md5Hash或Md5SaltHash别名

- plainText：明文

返回：密文

### MD5SaltEncrypt

```text
M.Simple.Expand.Models.MD5EncryptResultModel MD5SaltEncrypt(System.String)
```

重载或注释详情请对照功能手册与源码。

### MD5SaltEncrypt

```text
System.String MD5SaltEncrypt(System.String, System.String)
```

重载或注释详情请对照功能手册与源码。

### MD5SaltVerify

```text
Boolean MD5SaltVerify(System.String, System.String, System.String)
```

M.Simple.Expand扩展MD5验证

- plainText：明文

- cipherText：密文

- encryptSecret：盐值

返回：bool

### MD5Verify

```text
Boolean MD5Verify(System.String, System.String)
```

M.Simple.Expand扩展MD5验证

- plainText：明文

- cipherText：密文

### Md5Hash

```text
System.String Md5Hash(System.String)
```

历史MD5摘要别名，结果与MD5Encrypt完全一致，仅供旧协议兼容。

- text：原文；null和空串沿用历史空结果

返回：历史Base64摘要或空串；摘要不可解密

### Md5SaltHash

```text
M.Simple.Expand.Models.MD5EncryptResultModel Md5SaltHash(System.String)
```

重载或注释详情请对照功能手册与源码。

### Md5SaltHash

```text
System.String Md5SaltHash(System.String, System.String)
```

重载或注释详情请对照功能手册与源码。

### Merge

```text
System.Collections.Generic.Dictionary`2[TKey,TValue] Merge[TKey,TValue](System.Collections.Generic.Dictionary`2[TKey,TValue], TKey, TValue)
```

M.Simple.Expand扩展存在时更改,不存在时添加

- dictionary：之前字典

- key：Key

- value：Value

返回：添加后的字典

### MergeIgnore

```text
System.Collections.Generic.Dictionary`2[TKey,TValue] MergeIgnore[TKey,TValue](System.Collections.Generic.Dictionary`2[TKey,TValue], TKey, TValue)
```

M.Simple.Expand扩展存在时忽略,不存在时添加

- dictionary：之前字典

- key：Key

- value：Value

返回：添加后的字典

### MergeIgnores

```text
System.Collections.Generic.Dictionary`2[TKey,TValue] MergeIgnores[TKey,TValue](System.Collections.Generic.Dictionary`2[TKey,TValue], System.Collections.Generic.Dictionary`2[TKey,TValue])
```

M.Simple.Expand扩展存在时忽略,不存在时添加

- targetDictionary：之前字典

- sourceDictionary：Key-Value需要添加的字典

返回：添加后的字典

### Merges

```text
System.Collections.Generic.Dictionary`2[TKey,TValue] Merges[TKey,TValue](System.Collections.Generic.Dictionary`2[TKey,TValue], System.Collections.Generic.Dictionary`2[TKey,TValue])
```

M.Simple.Expand扩展存在时更改,不存在时添加

- targetDictionary：之前字典

- sourceDictionary：Key-Value需要添加的字典

返回：添加后的字典

### ModifyField

```text
Void ModifyField[T,T2](T, T2, Boolean)
```

M.Simple.Expand扩展修改实体指定字段

### MoneyStringToDecimal

```text
System.Decimal MoneyStringToDecimal(System.String, Int32)
```

M.Simple.Expand扩展金额格式字符串转decimal，默认保留两位小数

- input：金额格式字符串

- digits：精度(保留的几位小数)

### NextDay

```text
System.DateTime NextDay(System.DateTime)
```

重载或注释详情请对照功能手册与源码。

### NextDay

```text
System.DateTime NextDay(System.Nullable`1[System.DateTime])
```

重载或注释详情请对照功能手册与源码。

### NextDay

```text
System.DateTime NextDay(System.Nullable`1[System.DateTime], System.DateTime)
```

重载或注释详情请对照功能手册与源码。

### PervDay

```text
System.DateTime PervDay(System.DateTime)
```

重载或注释详情请对照功能手册与源码。

### PervDay

```text
System.DateTime PervDay(System.Nullable`1[System.DateTime])
```

重载或注释详情请对照功能手册与源码。

### PervDay

```text
System.DateTime PervDay(System.Nullable`1[System.DateTime], System.DateTime)
```

重载或注释详情请对照功能手册与源码。

### RandomTake

```text
T RandomTake[T](System.Collections.Generic.IEnumerable`1[T])
```

M.Simple.Expand扩展随机获取集合中的一个元素

### Remove

```text
Void Remove[TKey,TValue](System.Collections.Generic.Dictionary`2[TKey,TValue], TKey)
```

M.Simple.Expand扩展删除

- dictionary：字典

- key：Key

返回：Value

### RemovePop

```text
TValue RemovePop[TKey,TValue](System.Collections.Generic.Dictionary`2[TKey,TValue], TKey)
```

M.Simple.Expand扩展获取值之后，再删除

- dictionary：字典

- key：Key

返回：删除的值

### Removes

```text
Void Removes[TKey,TValue](System.Collections.Generic.Dictionary`2[TKey,TValue], System.Collections.Generic.IEnumerable`1[TKey])
```

M.Simple.Expand扩展批量删除

- dictionary：字典

- keys：Key集合

返回：Value

### ReverseString

```text
System.String ReverseString(System.String)
```

字符串反转

### RsaDecrypt

```text
System.String RsaDecrypt(System.String, System.String)
```

M.Simple.Expand扩展RSA解密

- cipherText：密文

- privateKey：私钥

返回：明文

### RsaDecryptWithBlock

```text
System.String RsaDecryptWithBlock(System.String, System.String)
```

M.Simple.Expand扩展RSA解密(分段)

- cipherText：密文

- privateKey：私钥

返回：明文

### RsaEncrypt

```text
M.Simple.Expand.Models.RSAEncryptResultModel RsaEncrypt(System.String)
```

重载或注释详情请对照功能手册与源码。

### RsaEncrypt

```text
System.String RsaEncrypt(System.String, System.String)
```

重载或注释详情请对照功能手册与源码。

### RsaEncryptWithBlock

```text
M.Simple.Expand.Models.RSAEncryptResultModel RsaEncryptWithBlock(System.String)
```

重载或注释详情请对照功能手册与源码。

### RsaEncryptWithBlock

```text
System.String RsaEncryptWithBlock(System.String, System.String)
```

重载或注释详情请对照功能手册与源码。

### RsaSignData

```text
System.String RsaSignData(System.String, System.String)
```

M.Simple.Expand扩展历史RSA签名：SHA-1与PKCS#1 v1.5；新协议使用RsaSignDataSha256

- plainText：明文

- encryptKey：秘钥

返回：签名密文

### RsaSignDataSha256

```text
System.String RsaSignDataSha256(System.String, System.String, System.Security.Cryptography.RSASignaturePadding)
```

使用RSA和SHA-256签名UTF-8原文，默认PSS，返回Base64签名。

- text：原文，不能为null

- privateKey：XML或PEM私钥；至少2048位

- padding：默认PSS；需对接PKCS#1 v1.5时显式传入Pkcs1

返回：Base64签名，不包含算法或密钥元数据

### RsaVerifyData

```text
Boolean RsaVerifyData(System.String, System.String, System.String)
```

M.Simple.Expand扩展历史RSA验签：SHA-1与PKCS#1 v1.5；新协议使用RsaVerifyDataSha256

- plainText：明文

- autograph：签名密文

- publickey：公钥

返回：签名密文

### RsaVerifyDataSha256

```text
Boolean RsaVerifyDataSha256(System.String, System.String, System.String, System.Security.Cryptography.RSASignaturePadding)
```

使用RSA和SHA-256验签，不自动尝试其他摘要或填充算法。

- text：UTF-8原文

- signature：Base64签名

- publicKey：XML或PEM公钥；至少2048位

- padding：默认PSS，必须与签名方一致

返回：签名不匹配返回false；无效Base64、密钥或参数抛异常

### SetConfigurationBasePath

```text
Microsoft.Extensions.Configuration.IConfigurationBuilder SetConfigurationBasePath(Microsoft.Extensions.Configuration.IConfigurationBuilder, System.String)
```

M.Simple.Expand扩展自定义扩展方法，模拟 SetBasePath 的功能

### SetPropertyValue

```text
Void SetPropertyValue(System.Object, System.String, System.Object)
```

按名称设置公开实例属性；字符串值沿用 SetStringValue 的类型转换规则。

### SetStringValue

```text
Void SetStringValue(System.Reflection.PropertyInfo, System.Object, System.String)
```

M.Simple.Expand扩展设置属性的值

### Sha256Hash

```text
System.String Sha256Hash(System.String)
```

计算UTF-8文本的SHA-256摘要，返回Base64；空串计算标准空消息摘要。

- text：原文，不能为null

返回：Base64编码的32字节摘要

### Shuffle

```text
System.Collections.Generic.IEnumerable`1[T] Shuffle[T](System.Collections.Generic.IEnumerable`1[T])
```

M.Simple.Expand扩展随机打乱集合元素顺序

### SplitBatch

```text
System.Collections.Generic.IEnumerable`1[System.Collections.Generic.IEnumerable`1[T]] SplitBatch[T](System.Collections.Generic.IEnumerable`1[T], Int32)
```

M.Simple.Expand扩展按批次处理集合

- batchSize：每批次大小

### SwapCase

```text
System.String SwapCase(System.String)
```

M.Simple.Expand扩展大小写字母互转（大写转小写，小写转大写）

- str：任意字符串

返回：大小写互换后的字符串

### TakeLast

```text
System.Collections.Generic.IEnumerable`1[T] TakeLast[T](System.Collections.Generic.IEnumerable`1[T], Int32)
```

M.Simple.Expand扩展取集合最后 N 条元素（无需全遍历，性能优化）

### ToChinese

```text
System.String ToChinese(System.Decimal)
```

M.Simple.Expand扩展数据转中文大写：四舍五入后保留两位小数

### ToChineseDateString

```text
System.String ToChineseDateString(System.DateTime)
```

重载或注释详情请对照功能手册与源码。

### ToChineseDateString

```text
System.String ToChineseDateString(System.Nullable`1[System.DateTime])
```

重载或注释详情请对照功能手册与源码。

### ToChineseDateString

```text
System.String ToChineseDateString(System.Nullable`1[System.DateTime], System.DateTime)
```

重载或注释详情请对照功能手册与源码。

### ToChineseDateTimeString

```text
System.String ToChineseDateTimeString(System.DateTime, Boolean)
```

重载或注释详情请对照功能手册与源码。

### ToChineseDateTimeString

```text
System.String ToChineseDateTimeString(System.Nullable`1[System.DateTime], Boolean)
```

重载或注释详情请对照功能手册与源码。

### ToChineseDateTimeString

```text
System.String ToChineseDateTimeString(System.Nullable`1[System.DateTime], System.DateTime, Boolean)
```

重载或注释详情请对照功能手册与源码。

### ToComboBoxs

```text
M.Simple.Expand.Models.ComboBoxIntViewModel ToComboBoxs[T](M.Simple.Expand.Models.ComboBoxIntViewModel, System.Collections.Generic.IEnumerable`1[System.Int32])
```

M.Simple.Expand扩展将枚举类转换成下拉列表

- values：指定值集合

### ToCover

```text
System.String ToCover(System.String, Char)
```

M.Simple.Expand扩展隐藏部分字符

### ToDBC

```text
System.String ToDBC(System.String)
```

M.Simple.Expand扩展全角转半角的函数(DBC case)

- input：任意字符串

返回：半角字符串

### ToDataTable

```text
System.Data.DataTable ToDataTable(System.Collections.IList)
```

M.Simple.Expand扩展将List数据转换为DataTable

### ToDefaultDate

```text
System.String ToDefaultDate(System.DateTime)
```

重载或注释详情请对照功能手册与源码。

### ToDefaultDate

```text
System.String ToDefaultDate(System.Nullable`1[System.DateTime])
```

重载或注释详情请对照功能手册与源码。

### ToDefaultDate

```text
System.String ToDefaultDate(System.Nullable`1[System.DateTime], System.DateTime)
```

重载或注释详情请对照功能手册与源码。

### ToDictionarySafe

```text
System.Collections.Generic.Dictionary`2[TKey,T] ToDictionarySafe[T,TKey](System.Collections.Generic.IEnumerable`1[T], System.Func`2[T,TKey], System.Collections.Generic.IEqualityComparer`1[TKey])
```

M.Simple.Expand扩展转换为字典（重复键时取最后一个值）

### ToDictionarys

```text
System.Collections.Generic.Dictionary`2[TKey,TValue] ToDictionarys[TModel,TKey,TValue](System.Collections.Generic.IEnumerable`1[TModel], System.Func`2[TModel,TKey], System.Func`2[TModel,TValue])
```

M.Simple.Expand扩展列表转换成字典(自动忽略重复数据)

- list：列表

- keySelector：用于从每个元素中提取键的函数

- elementSelector：用于从每个元素产生结果元素值的转换函数

返回：Value

### ToEnum

```text
T ToEnum[T](System.String)
```

M.Simple.Expand扩展根据字符串转成指定枚举值

返回：返回指定枚举值

### ToEnumText

```text
System.String ToEnumText[T](Int32)
```

重载或注释详情请对照功能手册与源码。

### ToEnumText

```text
System.String ToEnumText[T](System.Nullable`1[System.Int32])
```

重载或注释详情请对照功能手册与源码。

### ToFirstPinyin

```text
System.String ToFirstPinyin(System.String)
```

M.Simple.Expand扩展汉字转化为拼音首字母

- chineseStr：汉字

返回：首字母

### ToFormatMoney

```text
System.String ToFormatMoney(System.Decimal, M.Simple.Expand.Enums.FormatMoneyEnum)
```

重载或注释详情请对照功能手册与源码。

### ToFormatMoney

```text
System.String ToFormatMoney(System.Nullable`1[System.Decimal], M.Simple.Expand.Enums.FormatMoneyEnum)
```

重载或注释详情请对照功能手册与源码。

### ToHashCode

```text
Int32 ToHashCode(System.String, System.Object[])
```

M.Simple.Expand扩展获取hashCode

### ToInt32

```text
Int32 ToInt32(System.Enum)
```

M.Simple.Expand扩展将枚举值转换为Int32

- source：枚举值

### ToLists

```text
System.Collections.Generic.List`1[T] ToLists[T](System.Data.DataTable)
```

M.Simple.Expand扩展将DataTable数据转换成List

### ToLunarCalendarDate

```text
System.String ToLunarCalendarDate(System.DateTime)
```

重载或注释详情请对照功能手册与源码。

### ToLunarCalendarDate

```text
System.String ToLunarCalendarDate(System.Nullable`1[System.DateTime])
```

重载或注释详情请对照功能手册与源码。

### ToLunarCalendarDate

```text
System.String ToLunarCalendarDate(System.Nullable`1[System.DateTime], System.DateTime)
```

重载或注释详情请对照功能手册与源码。

### ToPastCurrentTime

```text
System.String ToPastCurrentTime(System.DateTime, System.Nullable`1[System.DateTime], M.Simple.Expand.Enums.LanguageEnum)
```

M.Simple.Expand扩展距离当前时间过去多久

- language：语言：中文；英文

### ToPinYin

```text
System.String ToPinYin(System.String)
```

M.Simple.Expand扩展汉字转化为拼音

- chineseStr：汉字

返回：全拼

### ToPropertyDictionary

```text
System.Collections.Generic.Dictionary`2[System.String,System.Object] ToPropertyDictionary(System.Object, Boolean, Boolean, System.Collections.Generic.IEnumerable`1[System.String])
```

将公开可读实例属性浅拷贝到字典。默认保留 null、使用属性名称；显示名称冲突会报错。

### ToRound

```text
System.Decimal ToRound(System.Decimal, Int32)
```

重载或注释详情请对照功能手册与源码。

### ToRound

```text
System.Decimal ToRound(System.Nullable`1[System.Decimal], Int32)
```

重载或注释详情请对照功能手册与源码。

### ToSBC

```text
System.String ToSBC(System.String)
```

M.Simple.Expand扩展半角转全角的函数(SBC case)

- input：任意字符串

返回：全角字符串

### ToTextDescriptions

```text
System.Collections.Generic.IDictionary`2[System.String,System.String] ToTextDescriptions(System.Type)
```

M.Simple.Expand扩展 转成枚举字符串值(Text)及描述值的字典

返回：枚举字符串值(Text)及描述值的字典

### ToTimesTampCode

```text
System.String ToTimesTampCode(System.DateTime)
```

M.Simple.Expand扩展时间戳编码

返回：yyyyMMddHHmmssfff

### ToValueDescriptions

```text
System.Collections.Generic.IDictionary`2[System.Int32,System.String] ToValueDescriptions(System.Type)
```

M.Simple.Expand扩展转成枚举值(Value)及描述值的字典

返回：枚举值(Value)及描述值的字典

### TryToEnum

```text
Boolean TryToEnum[T](System.String, T ByRef)
```

M.Simple.Expand扩展根据字符串转成指定枚举值

返回：返回指定枚举值

### UnderlineToCamel

```text
System.String UnderlineToCamel(System.String)
```

M.Simple.Expand扩展下划线命名转驼峰命名（如：user_name → userName）

### Where

```text
System.Data.DataTable Where(System.Data.DataTable, System.Func`2[System.Data.DataRow,System.Boolean])
```

M.Simple.Expand扩展根据条件筛选DataTable的行（类似Linq的Where）

- dt：源DataTable

- predicate：筛选条件

返回：筛选后的新DataTable

### WhereNotNull

```text
System.Collections.Generic.IEnumerable`1[T] WhereNotNull[T](System.Collections.Generic.IEnumerable`1[System.Nullable`1[T]])
```

重载或注释详情请对照功能手册与源码。

### WhereNotNull

```text
System.Collections.Generic.IEnumerable`1[T] WhereNotNull[T](System.Collections.Generic.IEnumerable`1[T])
```

重载或注释详情请对照功能手册与源码。

## M.Simple.Expand.FastAllPropertiesEqualityComparer`1

通过预编译委托比较实体的全部公共可读非索引属性；值类型、字符串及无可比较属性的类型使用自身相等规则。

### FastAllPropertiesEqualityComparer`1

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### Equals

```text
Boolean Equals(T, T)
```

### GetHashCode

```text
Int32 GetHashCode(T)
```

### Instance

```text
M.Simple.Expand.FastAllPropertiesEqualityComparer`1[T] Instance
```

## M.Simple.Expand.LongToStringConverter

将 long 输出为字符串，避免 JavaScript 大整数精度丢失；空值或无效字符串读作 0。

### LongToStringConverter

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### HandleNull

```text
Boolean HandleNull
```

### Read

```text
Int64 Read(System.Text.Json.Utf8JsonReader ByRef, System.Type, System.Text.Json.JsonSerializerOptions)
```

### Write

```text
Void Write(System.Text.Json.Utf8JsonWriter, Int64, System.Text.Json.JsonSerializerOptions)
```

## M.Simple.Expand.Models.AESEncryptResultModel

AES加密结果模型

### AESEncryptResultModel

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### CipherText

```text
System.String CipherText
```

密文

### IV

```text
Byte[] IV
```

初始化向量

### Key

```text
Byte[] Key
```

秘钥

## M.Simple.Expand.Models.ComboBoxIntModel

M.Simple.Expand扩展下拉框 数值类型选项

### ComboBoxIntModel

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### Text

```text
System.String Text
```

文本

### Value

```text
Int32 Value
```

值

## M.Simple.Expand.Models.ComboBoxIntViewModel

M.Simple.Expand扩展下拉框 数值类型选项

### ComboBoxIntViewModel

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### SelectOptions

```text
System.Collections.Generic.IEnumerable`1[M.Simple.Expand.Models.ComboBoxIntModel] SelectOptions
```

数值下拉框选项集

## M.Simple.Expand.Models.ComparesResults

M.Simple.Expand扩展实体对比结果模型

### ComparesResults

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### FiledName

```text
System.String FiledName
```

字段名称

### FiledNewValue

```text
System.String FiledNewValue
```

修改后的值

### FiledOldValue

```text
System.String FiledOldValue
```

修改前的值

### IsAdded

```text
System.Nullable`1[System.Boolean] IsAdded
```

是否新增

### IsDelete

```text
System.Nullable`1[System.Boolean] IsDelete
```

是否删除

### IsModify

```text
System.Nullable`1[System.Boolean] IsModify
```

是否修改

## M.Simple.Expand.Models.DatePeriod

M.Simple.Expand扩展日期集合

### DatePeriod

```text
Void .ctor(System.DateTime, System.DateTime)
```

构造函数

- startDate：开始日期

- endDate：结束日期

### EndDate

```text
System.DateTime EndDate
```

结束日期

### StartDate

```text
System.DateTime StartDate
```

开始日期

## M.Simple.Expand.Models.DateTimePeriod

M.Simple.Expand扩展日期时间集合

### DateTimePeriod

```text
Void .ctor(System.DateTime, System.DateTime)
```

构造

### EndTime

```text
System.DateTime EndTime
```

结束时间

### StartTime

```text
System.DateTime StartTime
```

开始时间

## M.Simple.Expand.Models.MD5EncryptResultModel

MD5加密结果模型

### MD5EncryptResultModel

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### CipherText

```text
System.String CipherText
```

密文

### EncryptSecret

```text
System.String EncryptSecret
```

秘钥

## M.Simple.Expand.Models.RSAEncryptResultModel

AES加密结果模型

### RSAEncryptResultModel

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### CipherText

```text
System.String CipherText
```

密文

### PrivateKey

```text
System.String PrivateKey
```

私钥

### PublicKey

```text
System.String PublicKey
```

公钥

## M.Simple.Expand.Models.RSAKeyModel

密钥类

- publicKey：共有key

- privateKey：私有key

### RSAKeyModel

```text
Void .ctor(System.String, System.String)
```

密钥类

- publicKey：共有key

- privateKey：私有key

### PrivateKey

```text
System.String PrivateKey
```

私有Key--可以加密也可以加密

### PublicKey

```text
System.String PublicKey
```

公有Key---加密key

## M.Simple.Expand.NullableLongToStringConverter

将 long? 输出为字符串；空值或无效字符串读作 null。

### NullableLongToStringConverter

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### HandleNull

```text
Boolean HandleNull
```

### Read

```text
System.Nullable`1[System.Int64] Read(System.Text.Json.Utf8JsonReader ByRef, System.Type, System.Text.Json.JsonSerializerOptions)
```

### Write

```text
Void Write(System.Text.Json.Utf8JsonWriter, System.Nullable`1[System.Int64], System.Text.Json.JsonSerializerOptions)
```

## M.Simple.Expand.PropertyEqualityComparer`2

通用按属性比较的比较器（适用于任何类型按指定属性判断相等）

### PropertyEqualityComparer`2

```text
Void .ctor(System.Func`2[T,TKey], System.Collections.Generic.IEqualityComparer`1[TKey])
```

构造函数

- keySelector：要比较的属性（如 u => u.Id）

- keyComparer：属性的比较器（默认EqualityComparer.Default）

### Equals

```text
Boolean Equals(T, T)
```

### GetHashCode

```text
Int32 GetHashCode(T)
```

## M.Simple.Expand.ShortCodeGenerator

短编码帮助

### GenerateShortCode

```text
System.String GenerateShortCode()
```

生成Base62短编码（基于雪花ID） 进程内复用固定节点号1的生成器，不保证跨进程或进程重启后的唯一性

返回：11位短编码，同一进程内共享生成器的序列状态

## M.Simple.Expand.SnowCodeGenerator

雪花编码帮助

### SnowCodeGenerator

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### GetSnowCode

```text
Int64 GetSnowCode()
```

生成雪花编码

### GetTimeStampSnowCode

```text
System.String GetTimeStampSnowCode()
```

生成雪花编码(包含时间戳)

## M.Simple.Expand.SnowflakeIdGenerator

### SnowflakeIdGenerator

```text
Void .ctor(Int64)
```

初始化雪花算法生成器

- workerId：机器ID（0-1023），分布式环境需保证唯一

### NextId

```text
Int64 NextId()
```

生成雪花ID（64位长整型） 性能：单机每秒可生成数百万个ID，线程安全

返回：唯一雪花ID

### NextIdString

```text
System.String NextIdString()
```

转换雪花ID为字符串（可选）

返回：字符串格式的雪花ID

## M.Simple.Expand.SysTextDateFormatConverter

将 DateTime? 输出为 yyyy/MM/dd，null 输出为空字符串；空值或无效日期读作 null。

### SysTextDateFormatConverter

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### HandleNull

```text
Boolean HandleNull
```

### Read

```text
System.Nullable`1[System.DateTime] Read(System.Text.Json.Utf8JsonReader ByRef, System.Type, System.Text.Json.JsonSerializerOptions)
```

### Write

```text
Void Write(System.Text.Json.Utf8JsonWriter, System.Nullable`1[System.DateTime], System.Text.Json.JsonSerializerOptions)
```

## M.Simple.Expand.SysTextDecimalConverter

将 decimal 保留两位小数（中点取偶）后输出为 JSON 数字，支持读取数字或数字字符串。

### SysTextDecimalConverter

```text
Void .ctor()
```

重载或注释详情请对照功能手册与源码。

### Read

```text
System.Decimal Read(System.Text.Json.Utf8JsonReader ByRef, System.Type, System.Text.Json.JsonSerializerOptions)
```

### Write

```text
Void Write(System.Text.Json.Utf8JsonWriter, System.Decimal, System.Text.Json.JsonSerializerOptions)
```

## M.Simple.Expand.UniqueCodeGenerator

唯一编码帮助

### GenerateGuidCode

```text
System.String GenerateGuidCode()
```

生成高性能唯一编码（Guid优化版） 格式：32位大写无分隔符（如：550E8400E29B41D4A716446655440000） 性能：单机每秒可生成百万级编码

返回：32位唯一编码

### GenerateTimeStampGuidCode

```text
System.String GenerateTimeStampGuidCode()
```

生成带时间戳的唯一编码（可排序） 格式：UTC时间自0001-01-01起的毫秒数 + 完整32位大写无分隔符GUID 时间戳仅提供毫秒级时间顺序，同一毫秒内不保证生成顺序；唯一性依赖完整GUID

返回：带时间戳的唯一编码

## 源码目录索引

### Extensions

- `Extensions/Extensions.ConfigurationBuilder.cs`

- `Extensions/Extensions.Cryptography.cs`

- `Extensions/Extensions.DataTable.cs`

- `Extensions/Extensions.DateTime.cs`

- `Extensions/Extensions.Dictionary.cs`

- `Extensions/Extensions.Encrypt.cs`

- `Extensions/Extensions.EntityCompare.cs`

- `Extensions/Extensions.Enum.cs`

- `Extensions/Extensions.Guid.cs`

- `Extensions/Extensions.IList.cs`

- `Extensions/Extensions.Money.cs`

- `Extensions/Extensions.Reflection.cs`

- `Extensions/Extensions.String.cs`

### Attributes

- `Attributes/CompareValueAttribute.cs`

- `Attributes/ModifyValueAttribute.cs`

- `Attributes/MyValidationAttribute.cs`

### Comparers

- `Comparers/FastAllPropertiesEqualityComparer.cs`

- `Comparers/PropertyEqualityComparer.cs`

### Models

- `Models/AESEncryptResultModel.cs`

- `Models/ComboBoxIntModel.cs`

- `Models/ComparesResults.cs`

- `Models/DateTimePeriod.cs`

### Helper

- `Helper/ChineseCalendarHelper.cs`

- `Helper/EncryptHelper.cs`

- `Helper/JsonTextConverterHelper.cs`

- `Helper/Public/AppSetting.cs`

- `Helper/Public/SnowCodeGenerator.cs`
