# M.Simple.Authorization.Sample

三个权限包的完整可运行示例：ASP.NET Core + SQLite + 外部角色来源。只建立五张权限表，用户角色由 ExistingRoles 演示适配。

```powershell
# 无 HTTP 上下文验证：能力查询、角色范围并集和租户隔离。
dotnet run --project M.Simple.Authorization.Sample -- --verify

# 启动 Web 示例，每次进程启动创建新的内存数据。
dotnet run --project M.Simple.Authorization.Sample -- --urls http://127.0.0.1:5196
```

```powershell
# 未认证：401。
curl.exe -i http://127.0.0.1:5196/orders

# alice 具有 sales + finance 角色，订单列表与导出均返回 1、2。
curl.exe -H "Authorization: Bearer demo-alice" http://127.0.0.1:5196/permissions/orders
curl.exe -H "Authorization: Bearer demo-alice" http://127.0.0.1:5196/orders
curl.exe -H "Authorization: Bearer demo-alice" http://127.0.0.1:5196/orders/export

# bob 已认证但无授权：403。
curl.exe -i -H "Authorization: Bearer demo-bob" http://127.0.0.1:5196/orders

# alice 只能删除本人草稿；订单 2 返回 404，订单 1 返回 204。
curl.exe -i -X DELETE -H "Authorization: Bearer demo-alice" http://127.0.0.1:5196/orders/2
curl.exe -i -X DELETE -H "Authorization: Bearer demo-alice" http://127.0.0.1:5196/orders/1
```

四条种子订单：1 为 alice 的订单；2 为 finance 部门；3 不属于任何允许范围；4 属于另一租户。demo-alice、demo-bob 是示例认证处理器的固定演示凭据，真实项目改用自己的 JWT/Cookie 认证。

删除在同一 SQL 中限定租户、授权范围、目标和草稿状态。数据范围与操作权限分别验证，前端能力仅用于展示页面和按钮。
