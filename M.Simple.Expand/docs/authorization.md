# M.Simple.Authorization

.NET 8 通用权限核心：页面访问、按钮操作、按操作划分的数据范围。无第三方包依赖，不依赖 HTTP、EF Core 或现有用户系统。

## 包与依赖

| 包 | 职责 | 依赖 |
| --- | --- | --- |
| M.Simple.Authorization | 权限目录、授权计算、范围描述、来源解释 | 无 |
| M.Simple.Authorization.AspNetCore | Policy、接口鉴权、身份声明、前端能力查询 | 核心包、Microsoft.AspNetCore.App |
| M.Simple.Authorization.EntityFrameworkCore | SQL 过滤、强类型映射、可选五/七张权限表 | 核心包、Microsoft.EntityFrameworkCore.Relational 8.0.22 |

两个接入包互不依赖，不依赖 M.Simple.EntityFrameworkCore；数据库驱动由宿主选择。

## 模型与规则

- 主体：`PermissionSubject(Id, Type, TenantId)`，支持用户和服务账号。空租户明确表示单租户，不表示全部租户。
- 资源：稳定编码，例如 `orders`；显示名称、前端地址、菜单树独立维护。
- 操作：`access` 对应页面访问，`create/update/delete/export` 等对应按钮能力，`read` 对应查询。
- 数据范围：绑定具体操作，修改和导出可以采用不同范围。
- `All`：允许全部业务数据，仍须满足 EF 映射中的租户和强制隔离条件。
- `Restricted`：必须包含有效范围条目，多条范围取并集，单条规则内部可表达多个必要条件。
- `None`：无范围，用于拒绝授权。数据操作的 Allow 不接受 None。
- 多角色与个人直接允许取并集；显式拒绝整个操作优先；没有有效允许授权则拒绝。
- 未知或停用资源/操作拒绝；错误授权配置抛出 `PermissionConfigurationException`。核心只描述规则，具体查询适配负责验证规则是否可执行。
- 每次判断返回来源 `Sources` 与原因 `Reason`。首版不缓存，也不内置角色嵌套、范围相减或任意 SQL 规则。

访问页面和业务操作是不同权限。需要页面访问与查询同时满足时，在接口上分别声明。前端隐藏按钮不能代替后端鉴权。

## 主要 API

| API | 用途 |
| --- | --- |
| `EvaluateAsync(subject, resource, action, ct)` | 获取允许/拒绝、范围、原因和授权来源 |
| `AuthorizeAsync(subject, resource, action, ct)` | 拒绝时抛出 PermissionDeniedException |
| `GetCapabilitiesAsync(subject, resource, ct)` | 获取 CanAccess 和允许的操作编码 |
| `ISubjectRoleProvider` | 读取当前主体有效角色；外部角色系统适配点 |
| `IPermissionGrantStore` | 读取给定资源操作下的个人与角色授权 |
| `IPermissionDefinitionProvider` | 从代码目录或数据库读取权限定义 |
| `IPermissionMergePolicy` | 应用级替换合并规则 |

`GetCapabilitiesAsync` 是 UI 能力提示，不是数据范围执行结果；实际查询必须再次鉴权并过滤。

## 无 Web、无 EF 的完整调用

```csharp
using M.Simple.Authorization;

var catalog = new PermissionCatalog(new PermissionResource(
    "orders", "订单", new[]
    {
        new PermissionAction("access", "访问页面"),
        new PermissionAction("read", "查询", ScopeRequired: true)
    }));
var permissions = new PermissionService(
    catalog,
    new EmptySubjectRoleProvider(),
    new DirectGrantStore(),
    new DefaultPermissionMergePolicy());

var subject = new PermissionSubject("alice", TenantId: "company-a");
var capabilities = await permissions.GetCapabilitiesAsync(subject, "orders");
var decision = await permissions.EvaluateAsync(subject, "orders", "read");
Console.WriteLine($"{capabilities.CanAccess}, {decision.Scope.Mode}");

sealed class DirectGrantStore : IPermissionGrantStore
{
    public Task<IReadOnlyCollection<PermissionGrant>> GetGrantsAsync(
        PermissionSubject subject,
        IReadOnlyCollection<string> roleIds,
        string resource,
        string action,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyCollection<PermissionGrant> grants =
            subject is { Id: "alice", Type: "user", TenantId: "company-a" }
            && resource == "orders" && action is "access" or "read"
                ? new[] { new PermissionGrant("direct:alice", PermissionEffect.Allow, DataScope.All) }
                : Array.Empty<PermissionGrant>();
        return Task.FromResult(grants);
    }
}
```

范围为 Restricted 时，使用 `DataScopeClause.Create("departments", new { values = new[] { "D1" } })` 构造参数。

## 接入与扩展边界

授权存储只负责返回当前主体、有效角色、租户、资源与操作的匹配授权。宿主负责角色启停、组织关系、授权维护事务、操作审计及迁移。主键/角色标识使用稳定 ID，不使用可修改的角色名称。

自定义角色来源必须过滤租户、主体类型、有效时间与停用角色。`IPermissionChangeNotifier` 是可选缓存装饰器的失效契约，首版没有缓存或通知实现；默认每次读取当前存储。多次调用不是跨查询的数据库快照，需要一致快照时由宿主开启合适事务。

完整 Web、外部角色适配与 SQLite 示例：`M.Simple.Authorization.Sample`。

```powershell
dotnet run --project M.Simple.Authorization.Sample -- --verify
dotnet test M.Simple.Authorization.Test --configuration Release
```
