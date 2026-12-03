# M.Simple.Authorization.EntityFrameworkCore

.NET 8 / EF Core 8 数据范围过滤与可选权限存储。直接依赖 Microsoft.EntityFrameworkCore.Relational 8.0.22 和核心包，不依赖 ASP.NET Core、M.Simple.EntityFrameworkCore 或具体数据库驱动。

## 注册与查询

```csharp
using M.Simple.Authorization;
using M.Simple.Authorization.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

// AppDbContext 已由宿主注册；SQLite/MySQL/SQL Server 驱动由宿主选择。
services.AddSimpleAuthorizationStore<AppDbContext>();
services.AddDataScope<Order>("orders", _ => new DataScopeMapping<Order>()
    .Tenant(x => x.TenantId)
    .Require(_ => x => !x.Deleted)
    .Owner("owner", x => x.CreatedBy)
    .Values("departments", x => x.DepartmentId));

// 在 AppDbContext.OnModelCreating 中注册权限模型。
modelBuilder.AddSimpleAuthorization();

// 业务查询：先过滤，再分页、统计或导出。
var query = await scopes.ApplyAsync(db.Orders, subject, "orders", "read", cancellationToken);
var count = await query.CountAsync(cancellationToken);
var rows = await query.OrderBy(x => x.Id).Take(20).ToListAsync(cancellationToken);
```

`scopes` 为注入的 `IDataScopeService`，subject 为受信任的 `PermissionSubject`。操作定义必须设置 `ScopeRequired=true`，即使允许 All 也必须注册对应业务模型映射。

`Owner` 匹配字符串主体 ID；`Values<TValue>` 接受参数 `{"values":[...]}`，支持字符串、数字等 EF 可翻译的字段类型。空集合匹配零行。部门层级、组织关系由宿主提供自定义规则。

## 关联查询规则

映射按作用域创建，可以使用当前 DbContext 构造数据库子查询：

```csharp
services.AddDataScope<Order>("orders", provider =>
{
    var db = provider.GetRequiredService<AppDbContext>();
    return new DataScopeMapping<Order>()
        .Tenant(x => x.TenantId)
        .Rule("department-duty", (subject, parameters) =>
            order => db.DepartmentDuties.Any(d =>
                d.TenantId == subject.TenantId
                && d.UserId == subject.Id
                && d.DepartmentId == order.DepartmentId));
});
```

每个模型和资源只能有一个映射；多个投影模型可以分别注册。多个范围取 OR，Tenant 和 Require 条件始终取 AND。多租户主体缺少 Tenant 映射时抛出配置异常，空租户并非通配。

规则应返回数据库可翻译表达式；包不会回退到内存过滤。SQL 翻译在查询执行时由驱动验证。不要在规则中加载全部业务 ID 或注入任意 SQL。

## 默认数据库结构

| 表 | 作用 | 唯一约束 |
| --- | --- | --- |
| auth_resource | 稳定资源编码及启停 | Code |
| auth_action | 资源操作及 ScopeRequired | ResourceId + Code |
| auth_role | 可选内置角色 | TenantId + RoleId；TenantId + Code |
| auth_subject_role | 可选主体角色关系及生效时间 | TenantId + SubjectType + SubjectId + RoleId |
| auth_role_grant | 角色的允许/拒绝与范围模式 | TenantId + RoleId + ActionId |
| auth_subject_grant | 主体直接授权 | TenantId + SubjectType + SubjectId + ActionId |
| auth_grant_scope | 范围编码和 ParametersJson | 两个授权外键必须且只能填写一个 |

资源与操作目录为应用级；角色和授权按 TenantId 隔离。主键使用 Guid，外部角色标识为最长 128 的字符串。内置角色使用 Id 技术主键、RoleId 稳定关联标识。公共字段包含 CreatedAtUtc/CreatedBy/ModifiedAtUtc/ModifiedBy，宿主负责更新审计值。授权条件与枚举的语义由计算服务验证，范围归属由数据库检查约束保证。

### 写入授权

```csharp
var resource = new PermissionResourceEntity { Code = "orders", Name = "订单" };
var read = new PermissionActionEntity
{
    ResourceId = resource.Id,
    Code = "read",
    Name = "查询",
    ScopeRequired = true
};
var grant = new PermissionRoleGrantEntity
{
    TenantId = "company-a",
    RoleId = "sales",
    ActionId = read.Id,
    Effect = PermissionEffect.Allow,
    ScopeMode = DataScopeMode.Restricted
};
var scope = new PermissionGrantScopeEntity
{
    RoleGrantId = grant.Id,
    RuleCode = "departments",
    ParametersJson = "{\"values\":[\"sales\"]}"
};
// 内置角色模式须先创建同租户 sales 角色；此处为授权数据示例。
db.AddRange(resource, read, grant, scope);
await db.SaveChangesAsync(cancellationToken);
```

Deny 使用 `ScopeMode=None` 且不配置范围条目。启用 Restricted 的授权和范围条目必须作为一个事务写入。包不自动保存或执行迁移，不提供无鉴权的授权管理端点。

### 外部角色适配

```csharp
// 服务注册：不注册默认内置角色来源。
services.AddSimpleAuthorizationStore<AppDbContext>(useBuiltInRoles: false);
services.AddScoped<ISubjectRoleProvider, ExistingRoleProvider>();

// DbContext：只映射五张权限表，不创建内置角色表或角色外键。
modelBuilder.AddSimpleAuthorization(includeRoles: false);
```

ExistingRoleProvider 调用原用户角色 Repository，按租户、主体类型、有效时间和角色启停返回字符串角色 ID。`auth_role_grant.RoleId` 保存相同外部 ID，无须复制角色。两个布尔选项必须一致。

若授权表也已有，改为 `AddSimpleAuthorizationEntityFrameworkCore()`，自行注册 `IPermissionDefinitionProvider`、`IPermissionGrantStore`、`ISubjectRoleProvider`，无需映射任何默认权限表。

### 迁移

```powershell
dotnet ef migrations add AddAuthorization --project YourDataProject --startup-project YourApiProject
dotnet ef database update --project YourDataProject --startup-project YourApiProject
```

迁移和部署由宿主检查执行。默认没有替宿主创建/更新生产数据库的行为。数据库编码排序规则应与稳定权限编码的大小写约定一致。

## 单条、批量及写入

```csharp
await scopes.AuthorizeResourceAsync(db.Orders, x => x.Id == id,
    subject, "orders", "update", cancellationToken);

await scopes.AuthorizeBatchAsync(db.Orders, x => x.Id, ids,
    subject, "orders", "delete", cancellationToken);

// 推荐将范围、目标和业务状态一起放入写入 SQL。
var writable = await scopes.ApplyAsync(db.Orders, subject, "orders", "delete", cancellationToken);
var deleted = await writable.Where(x => x.Id == id && x.Draft)
    .ExecuteDeleteAsync(cancellationToken);
```

单条检查要求传入唯一记录谓词；批量检查对键去重，全部记录必须存在且有权限。检查后再写入应使用合适事务；包不自动开启事务。新增没有现存行，宿主需根据目标归属和业务规则校验后写入。

## 验证与限制

测试使用真实 SQLite 查询，覆盖默认表、外部角色、角色并集、直接拒绝、租户、软删除、批量及受限写入。其他数据库驱动需宿主按部署环境验证。首版不提供权限缓存、管理界面、组织树、数据库审计日志或预制迁移。
