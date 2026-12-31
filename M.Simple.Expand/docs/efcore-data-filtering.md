# M.Simple.EntityFrameworkCore.DataFiltering

独立的 .NET 8 `IQueryable<T>` 过滤包。核心不依赖 EF Core 或 ASP.NET Core；业务宿主通过映射声明可过滤字段，并通过 scope provider 提供当前主体的权限范围。

## 集合字段交集

```csharp
public sealed class Order
{
    public long Id { get; set; }
    public List<string> DepartmentIds { get; set; } = [];
    public List<int> ProductIds { get; set; } = [];
}

var mapping = DataFilterMap.For<Order>()
    .Collection("departments", x => x.DepartmentIds)
    .Collection<int>("products", "ProductIds");
var scope = DataFilterScope.Restricted(DataFilter.And(
    DataFilter.Overlaps("departments", allowedDepartmentIds),
    DataFilter.Overlaps("products", allowedProductIds)));

var rows = await db.Orders.WhereDataScope(scope, mapping)
    .OrderBy(x => x.Id).Take(20).ToListAsync(cancellationToken);
```

`Overlaps` 要求实体集合与权限集合至少有一个相同值。`CoveredBy` 要求实体集合非空且所有值都在权限集合中；`ContainsAll` 要求实体集合非空且含有全部权限值。空或 null 实体集合、空权限集合均匹配不到数据。底层 Provider 必须能翻译集合 `Any` 和成员查询。SQLite JSON 查询已在包测试中验证，其他数据库需使用目标驱动验证。

## 动态配置

mapping 可由表达式配置，也可从白名单验证后的 JSON 构建：

```csharp
var mapping = DataFilterMapping<Order>.FromJson("""
[
  { "name": "departments", "path": "DepartmentIds", "kind": "collection" },
  { "name": "amount", "path": "Amount", "kind": "field" }
]
""", allowedPaths);
```

动态规则可用 `And`、`Or`、`Equal`、`In`、大小比较、`Between`、`IsNull` 和集合操作构建。支持集合对象指定匹配属性：

```csharp
DataFilterMap.For<Order>().Collection("departments", x => x.Departments, item => item.Id);
DataFilterMap.For<Order>().Collection("departments", "Departments", "Id");
```

范围和字段映射分开配置。未知字段、未知操作符、值类型不匹配或无效范围均抛出配置错误。表达式不编译成委托，也不把数据查询提前物化。

## 权限来源

应用实现 `IDataFilterScopeProvider`，从可信的登录主体、租户和资源/操作取得权限并返回 `All`、`None` 或 `Restricted`。`WhereDataScopeAsync` 获取 scope 后仍返回未执行的 `IQueryable`。

`NamedSourceDataFilterScopeProvider` 从 JSON 规则解析 `operator`、`field`、`source`、`values`、`children`；`IDataFilterValueSource` 根据本次 `DataFilterContext` 解析命名权限源。`NamedDataFilterValueSource` 只调用显式注册的来源。多个同类来源用 `Or` 取并集，不同维度可用 `And` 取交集。范围每次调用重新解析，避免用户之间共享权限值；单次 scope 内重复来源只读取一次。

可运行的完整示例位于仓库根目录 `M.Simple.EntityFrameworkCore.DataFiltering.Sample/Program.cs`。运行：

```powershell
dotnet run --project M.Simple.EntityFrameworkCore.DataFiltering.Sample/M.Simple.EntityFrameworkCore.DataFiltering.Sample.csproj --configuration Release
```

权限 query 可通过 `InQuery` / `OverlapsQuery` 组合进同一个 Provider 查询，避免预先加载 ID 列表。权限查询与数据查询必须由同一 LINQ Provider 支持组合。Provider 调用方负责确保主体、租户、资源和操作来自服务端上下文。

`Require` 定义的业务或租户谓词始终与 scope 相交，即 `All` 也不会绕过它。动态 mapping 可以传入允许路径集合；JSON 中出现未列入白名单的路径会失败。操作符和命名来源同样应由宿主控制。

## 验证

测试覆盖集合语义、对象集合映射、标量过滤、空值保护、强制租户条件、JSON 配置、不同用户的动态权限来源，以及 SQLite SQL 中集合和查询型权限来源均留在数据库端。
