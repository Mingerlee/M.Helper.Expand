# M.Simple.Authorization.AspNetCore

.NET 8 页面和按钮权限的 ASP.NET Core Policy 接入。依赖 M.Simple.Authorization 和 Microsoft.AspNetCore.App，不依赖 EF Core。

## 注册

```csharp
using M.Simple.Authorization;
using M.Simple.Authorization.AspNetCore;

// 宿主自行注册 JWT/Cookie 等认证，以及定义、角色和授权来源。
builder.Services.AddScoped<IPermissionDefinitionProvider, MyDefinitions>();
builder.Services.AddScoped<IPermissionGrantStore, MyGrantStore>();
builder.Services.AddSimpleAuthorizationAspNetCore(options =>
{
    options.SubjectIdClaimType = System.Security.Claims.ClaimTypes.NameIdentifier;
    options.TenantIdClaimType = "tenant_id";
    options.RequireTenantId = true;
});
builder.Services.AddScoped<ISubjectRoleProvider, MyExistingRoles>();

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapSimplePermissionCapabilities();
app.MapGet("/orders", () => "由业务查询返回订单")
    .RequirePermission("orders", "access")
    .RequirePermission("orders", "read");
```

上面的 `MyDefinitions/MyGrantStore/MyExistingRoles` 为宿主实现；可运行的完整实现见 `M.Simple.Authorization.Sample/Program.cs`。使用默认 EF 存储时改为 `AddSimpleAuthorizationStore<AppDbContext>()` 即可注册定义与授权来源。

MVC 支持类或方法特性：

```csharp
[RequirePermission("orders", "export")]
public async Task<IActionResult> Export(CancellationToken cancellationToken)
{
    // 在业务查询中继续应用 export 操作的数据范围。
    return Ok(await orderService.ExportAsync(cancellationToken));
}
```

多个权限要求为 AND；不自动推断其他操作，也不自动应用数据过滤。ASP.NET Core 的 `[AllowAnonymous]` 仍按标准行为跳过鉴权，应由宿主明确使用。

## 身份及响应

默认从已认证身份的 NameIdentifier 读取用户 ID，从 `subject_type` 读取主体类型（默认 user），从 `tenant_id` 读取租户。同一主体和租户必须来自同一个已认证身份，不从请求头获取业务身份。

未认证返回标准 Challenge；已认证但不满足权限返回 Forbid。JWT 通常对应 401/403，Cookie 的跳转行为由宿主认证方案控制。配置错误不伪装成授权成功，由宿主异常处理记录和返回 500。

已有命名策略、默认策略和回退策略保留。此包注册 `IAuthorizationPolicyProvider`；已有自定义 PolicyProvider 的应用需要合并两者逻辑，不能用后注册覆盖来同时支持两套动态策略。

## 页面和按钮能力

`MapSimplePermissionCapabilities()` 显式映射已认证接口 `GET /permissions/{resource}`：

```json
{
  "resource": "orders",
  "canAccess": true,
  "actions": ["access", "read", "export"]
}
```

没有自动注册菜单或授权管理接口。前端按 actions 控制按钮；API 执行时再次鉴权。自定义能力接口可直接调用 `IPermissionService.GetCapabilitiesAsync`。

后台任务不依赖 `IPermissionSubjectAccessor.Current`，直接构造受信任的 `PermissionSubject` 调用核心服务。

## 运行示例

```powershell
dotnet run --project M.Simple.Authorization.Sample -- --urls http://127.0.0.1:5196
curl.exe -H "Authorization: Bearer demo-alice" http://127.0.0.1:5196/permissions/orders
curl.exe -H "Authorization: Bearer demo-alice" http://127.0.0.1:5196/orders
```

固定 demo 凭据只由示例认证处理器识别，实际应用继续使用自己的认证系统。
