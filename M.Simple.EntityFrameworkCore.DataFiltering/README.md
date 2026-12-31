# M.Simple.EntityFrameworkCore.DataFiltering

.NET 8 独立 `IQueryable<T>` 数据范围过滤包，无第三方依赖。支持标量字段、`List<T>` 等集合字段、多值权限源、对象集合属性、动态映射和嵌套规则。

## 基本调用

```csharp
using M.Simple.EntityFrameworkCore.DataFiltering;

var mapping = DataFilterMap.For<Order>()
    .Field("creator", x => x.CreatedBy)
    .Collection("departments", x => x.DepartmentIds)
    .Collection("products", x => x.ProductIds)
    .Require(x => x.TenantId == currentTenantId);

var scope = DataFilterScope.Restricted(DataFilter.And(
    DataFilter.Or(
        DataFilter.Equal("creator", currentUserId),
        DataFilter.Overlaps("departments", allowedDepartmentIds)),
    DataFilter.Overlaps("products", allowedProductIds)));

var filtered = db.Orders.WhereDataScope(scope, mapping);
var count = await filtered.CountAsync(cancellationToken);
var rows = await filtered.OrderBy(x => x.Id).Skip(0).Take(20)
    .ToListAsync(cancellationToken);
```

`Order` 的 `CreatedBy`、`TenantId` 是字符串，`DepartmentIds` 为 `List<string>`，`ProductIds` 为 `List<int>`。权限集合元素类型必须与匹配字段一致。核心不执行查询；`CountAsync`、`ToListAsync` 由宿主使用的 EF Core 提供。

| 操作 | 含义 |
| --- | --- |
| Equal / In / InQuery | 标量相等、集合成员、查询型成员 |
| GreaterThan / GreaterThanOrEqual | 标量大于、大于等于 |
| LessThan / LessThanOrEqual | 标量小于、小于等于 |
| Between / IsNull | 闭区间、字段为空 |
| Overlaps / OverlapsQuery | 实体集合与权限集合至少有一个共同值 |
| CoveredBy | 实体集合的每个值均在权限集合中 |
| ContainsAll | 实体集合包含权限集合的全部值 |
| And / Or | 可嵌套的交集、并集 |

集合操作中，空/null 实体集合和空权限集合均不匹配数据。嵌套属性的中间对象为 null 时不匹配条件。`All` 和 `None` 必须显式使用；`Require` 始终与范围相交，`All` 也不能绕过。`IsNull` 适用于标量，非可空值类型永远不匹配。

## 动态 mapping

```csharp
var mapping = DataFilterMapping<Order>.FromJson("""
[
  { "name": "departments", "path": "DepartmentIds", "kind": "collection" },
  { "name": "products", "path": "ProductIds", "kind": "collection" },
  { "name": "creator", "path": "CreatedBy", "kind": "field" }
]
""", new HashSet<string>(["DepartmentIds", "ProductIds", "CreatedBy"], StringComparer.Ordinal))
    .Require(x => x.TenantId == currentTenantId);
```

也可以逐项构建 `.Field("creator", "CreatedBy")`、`.Collection("departments", "DepartmentIds")`。字段路径区分大小写，支持嵌套公共属性。对象集合指定匹配属性：

```csharp
// Order.Departments 是 List<Department>，Department.Id 是 string。
var mapping = DataFilterMap.For<Order>()
    .Collection("departments", x => x.Departments, item => item.Id);
var dynamicMapping = DataFilterMap.For<Order>()
    .Collection("departments", "Departments", "Id");
```

对应 JSON 可增加 `"elementPath":"Id"`，路径白名单使用 `Departments[].Id`。配置只读取属性元数据，不执行任意 C#。将外部配置传入时应提供 `allowedPaths`；省略白名单仅用于可信服务端配置。mapping 构建完成后再复用，不要并发修改；包含当前租户闭包时按请求创建。

## 权限来源与动态 scope

已有权限服务可直接取集合并调用 `DataFilter.Overlaps`。统一接入时实现 `IDataFilterScopeProvider.GetScopeAsync(context, cancellationToken)`，返回完整 `DataFilterScope`。主体、租户、资源和操作来自可信服务端上下文；Provider 负责按资源和操作选择权限。

内置 `NamedSourceDataFilterScopeProvider` 支持 JSON 规则与命名权限源：

```csharp
var sources = new NamedDataFilterValueSource(
    new Dictionary<string, Func<DataFilterContext, CancellationToken, Task<IReadOnlyCollection<object?>>>>
    {
        ["departments"] = async (context, ct) =>
            (await permissions.GetDepartmentIdsAsync(context.SubjectId, context.TenantId, ct))
                .Cast<object?>().ToArray(),
        ["products"] = async (context, ct) =>
            (await permissions.GetProductIdsAsync(context.SubjectId, context.TenantId, ct))
                .Cast<object?>().ToArray()
    });
var provider = new NamedSourceDataFilterScopeProvider(sources, """
{
  "operator": "and",
  "children": [
    { "field": "departments", "operator": "overlaps", "source": "departments" },
    { "field": "products", "operator": "overlaps", "source": "products" }
  ]
}
""");
var context = new DataFilterContext(currentUserId, "orders", "read", currentTenantId);
var filtered = await db.Orders.WhereDataScopeAsync(provider, context, mapping, cancellationToken);
```

`permissions` 是宿主已有服务，上述方法分别返回字符串部门 ID 和整数品种 ID。同维度多个来源用 `or`，不同维度用 `and`；可任意嵌套。内置来源适配器只允许注册过的名称；也可自行实现 `IDataFilterValueSource`。

JSON 运算符使用 `equal`、`in`、`greaterThan`、`greaterThanOrEqual`、`lessThan`、`lessThanOrEqual`、`between`、`isNull`、`overlaps`、`coveredBy`、`containsAll`、`and`、`or`。条件使用 `source` 或 `values` 数组，两者不能同时提供；`isNull` 不接受二者。数组示例：`{"field":"amount","operator":"between","values":[10,100]}`，需要先映射相应金额字段。JSON 参数按目标属性类型反序列化，类型不兼容时报错。

命名规则 Provider 总是返回 Restricted；明确全量或禁止访问由宿主自定义 Provider 返回 `All` / `None`。权限值仅在本次解析中复用，下一次调用重新读取，避免跨用户复用。来源异常直接传播，不降级成全部权限。未知字段/运算符/配置属性、重复属性、错误值类型、空条件组均失败。JSON 规则由宿主按资源/操作选择，不能直接使用请求方提供的授权范围。

## 查询型权限源

```csharp
var allowed = db.DepartmentGrants
    .Where(x => x.UserId == currentUserId && x.TenantId == currentTenantId)
    .Select(x => x.DepartmentId);
var scope = DataFilterScope.Restricted(
    DataFilter.OverlapsQuery("departments", allowed));
var filtered = db.Orders.WhereDataScope(scope, mapping);
```

标量字段对应 `DataFilter.InQuery`。这些入口直接组合权限查询的表达式，不提前枚举权限 ID。数据和权限查询应来自同一可组合的 Provider/DbContext；跨数据库或跨 DbContext 不承诺支持。

## 运行与限制

```powershell
dotnet run --project M.Simple.EntityFrameworkCore.DataFiltering.Sample --configuration Release
dotnet test M.Simple.EntityFrameworkCore.DataFiltering.Test --configuration Release
```

仓库根目录的示例包含 `mapping.json`、`rule.json`、多来源权限和结果断言，无需数据库即可运行。测试另使用真实 SQLite/EF Core 8 验证集合 SQL、权限子查询、分页和计数。

核心保留 `IQueryable`，不调用 `Compile`、`AsEnumerable` 或提前加载业务数据。集合必须由 Provider 映射并可翻译；SQLite 的原生 primitive collection JSON 查询已验证。MySQL、SQL Server、导航对象集合及自定义值转换需要在各自模型/驱动上验证。查询翻译失败会抛错，不自动回退内存。数据库大小写/排序规则由宿主数据库决定。

过滤必须在分页、聚合和导出之前应用。它只约束使用该查询的读取，不自动覆盖遗漏过滤的查询、新增或写入授权，也不自动挂接到现有 Authorization 包。
