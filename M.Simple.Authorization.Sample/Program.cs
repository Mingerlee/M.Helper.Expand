using System.Security.Claims;
using System.Text.Encodings.Web;
using M.Simple.Authorization;
using M.Simple.Authorization.AspNetCore;
using M.Simple.Authorization.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
// 仅示例采用进程内 SQLite；真实项目由宿主配置数据库并执行迁移。
builder.Services.AddDbContext<OrdersDb>(o => o.UseSqlite("Data Source=authorization-demo;Mode=Memory;Cache=Shared"));
builder.Services.AddAuthentication("demo").AddScheme<AuthenticationSchemeOptions, DemoAuthentication>("demo", _ => { });
builder.Services.AddSimpleAuthorizationAspNetCore(o => o.RequireTenantId = true);
// 复用外部角色来源，只创建五张权限表，不复制用户和角色数据。
builder.Services.AddSimpleAuthorizationStore<OrdersDb>(useBuiltInRoles: false);
builder.Services.AddScoped<ISubjectRoleProvider, ExistingRoles>();
builder.Services.AddDataScope<Order>("orders", _ => new DataScopeMapping<Order>()
    .Tenant(x => x.TenantId)
    .Require(_ => x => !x.Deleted)
    .Owner("owner", x => x.CreatedBy)
    .Values("departments", x => x.DepartmentId));

var app = builder.Build();
await using var seedScope = app.Services.CreateAsyncScope();
var seedDb = seedScope.ServiceProvider.GetRequiredService<OrdersDb>();
// 保持连接直到宿主退出，使内存数据库在不同请求间存在。
await seedDb.Database.OpenConnectionAsync();
await seedDb.Database.EnsureCreatedAsync();
await SeedAsync(seedDb);

if (args.Contains("--verify", StringComparer.Ordinal))
{
    var subject = new PermissionSubject("alice", TenantId: "company-a");
    var permissions = seedScope.ServiceProvider.GetRequiredService<IPermissionService>();
    var scopes = seedScope.ServiceProvider.GetRequiredService<IDataScopeService>();
    var capabilities = await permissions.GetCapabilitiesAsync(subject, "orders");
    var query = await scopes.ApplyAsync(seedDb.Orders, subject, "orders", "read");
    var ids = await query.OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync();
    if (!capabilities.CanAccess || !ids.SequenceEqual(new[] { 1, 2 }))
        throw new InvalidOperationException("Unexpected permission result.");
    Console.WriteLine("PASS: external roles, capabilities, SQL filtering, department union and tenant isolation; visible orders: 1,2.");
    return;
}

app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/", () => "Authorization sample. Use Authorization: Bearer demo-alice or demo-bob. GET /permissions/orders, /orders, /orders/export; DELETE /orders/{id}.");
app.MapSimplePermissionCapabilities();

app.MapGet("/orders", async (OrdersDb db, IDataScopeService scopes, IPermissionSubjectAccessor identity, CancellationToken ct) =>
{
    var query = await scopes.ApplyAsync(db.Orders, identity.Current!, "orders", "read", ct);
    return await query.OrderBy(x => x.Id).ToArrayAsync(ct);
}).RequirePermission("orders", "access").RequirePermission("orders", "read");

// 导出与列表使用相同的范围配置；实际文件生成交给业务系统。
app.MapGet("/orders/export", async (OrdersDb db, IDataScopeService scopes, IPermissionSubjectAccessor identity, CancellationToken ct) =>
{
    var query = await scopes.ApplyAsync(db.Orders, identity.Current!, "orders", "export", ct);
    return await query.OrderBy(x => x.Id).ToArrayAsync(ct);
}).RequirePermission("orders", "export");

app.MapDelete("/orders/{id:int}", async (int id, OrdersDb db, IDataScopeService scopes, IPermissionSubjectAccessor identity, CancellationToken ct) =>
{
    var query = await scopes.ApplyAsync(db.Orders, identity.Current!, "orders", "delete", ct);
    // 将授权范围与业务条件一起放入 SQL，避免检查通过后再对无范围查询写入。
    var affected = await query.Where(x => x.Id == id && x.Draft).ExecuteDeleteAsync(ct);
    return affected == 1 ? Results.NoContent() : Results.NotFound();
}).RequirePermission("orders", "delete");

await app.RunAsync();

static async Task SeedAsync(OrdersDb db)
{
    var resource = new PermissionResourceEntity { Code = "orders", Name = "订单" };
    db.Add(resource);
    foreach (var (code, name, scopeRequired) in new[]
    {
        ("access", "访问页面", false), ("read", "查询", true),
        ("export", "导出", true), ("delete", "删除", true)
    })
    {
        var action = new PermissionActionEntity
        {
            ResourceId = resource.Id,
            Code = code,
            Name = name,
            ScopeRequired = scopeRequired
        };
        db.Add(action);
        foreach (var role in new[] { "sales", "finance" })
        {
            if (code == "delete" && role != "sales") continue;
            var grant = new PermissionRoleGrantEntity
            {
                TenantId = "company-a",
                RoleId = role,
                ActionId = action.Id,
                ScopeMode = scopeRequired ? DataScopeMode.Restricted : DataScopeMode.All
            };
            db.Add(grant);
            if (scopeRequired)
                db.Add(new PermissionGrantScopeEntity
                {
                    RoleGrantId = grant.Id,
                    RuleCode = role == "sales" ? "owner" : "departments",
                    ParametersJson = role == "sales" ? "{}" : "{\"values\":[\"finance\"]}"
                });
        }
    }
    db.AddRange(
        new Order { Id = 1, TenantId = "company-a", CreatedBy = "alice", DepartmentId = "sales", Amount = 100, Draft = true },
        new Order { Id = 2, TenantId = "company-a", CreatedBy = "bob", DepartmentId = "finance", Amount = 200, Draft = true },
        new Order { Id = 3, TenantId = "company-a", CreatedBy = "bob", DepartmentId = "other", Amount = 300 },
        new Order { Id = 4, TenantId = "company-b", CreatedBy = "alice", DepartmentId = "finance", Amount = 400 });
    await db.SaveChangesAsync();
}

public sealed class OrdersDb(DbContextOptions<OrdersDb> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddSimpleAuthorization(includeRoles: false);
}

public sealed class Order
{
    public int Id { get; set; }
    public string TenantId { get; set; } = "";
    public string CreatedBy { get; set; } = "";
    public string DepartmentId { get; set; } = "";
    public decimal Amount { get; set; }
    public bool Draft { get; set; }
    public bool Deleted { get; set; }
}

/// <summary>演示已有系统的角色查询；实际接入时调用现有角色 Repository。</summary>
public sealed class ExistingRoles : ISubjectRoleProvider
{
    public Task<IReadOnlyCollection<string>> GetRoleIdsAsync(PermissionSubject subject, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyCollection<string> roles = subject is { Type: "user", Id: "alice", TenantId: "company-a" }
            ? new[] { "sales", "finance" } : Array.Empty<string>();
        return Task.FromResult(roles);
    }
}

/// <summary>固定演示凭据，仅用于本示例。宿主应使用自身 JWT、Cookie 等认证。</summary>
public sealed class DemoAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var id = Request.Headers.Authorization.ToString() switch
        {
            "Bearer demo-alice" => "alice",
            "Bearer demo-bob" => "bob",
            _ => null
        };
        if (id == null) return Task.FromResult(AuthenticateResult.NoResult());
        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, id),
            new Claim("tenant_id", "company-a")
        }, Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}
