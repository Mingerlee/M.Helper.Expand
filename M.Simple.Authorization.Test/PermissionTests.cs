using System.Linq.Expressions;
using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using M.Simple.Authorization.AspNetCore;
using M.Simple.Authorization.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.Authorization.Test;

[TestClass]
public sealed class PermissionTests
{
    private static readonly PermissionSubject Alice = new("alice", TenantId: "t1");

    [TestMethod]
    public void Merge_CombinesRanges_AndDenyWins()
    {
        var policy = new DefaultPermissionMergePolicy();
        var operation = new PermissionAction("read", "查询", true);
        var grants = new[]
        {
            Restricted("role:sales", "owner", new { }),
            Restricted("role:finance", "departments", new { values = new[] { "d2" } })
        };
        var decision = policy.Merge(operation, grants);
        Assert.IsTrue(decision.Allowed);
        Assert.AreEqual(2, decision.Scope.Clauses.Count);
        CollectionAssert.AreEquivalent(new[] { "role:sales", "role:finance" }, decision.Sources.ToArray());
        Assert.AreEqual("ExplicitDeny", policy.Merge(operation, grants.Append(
            new PermissionGrant("subject:alice", PermissionEffect.Deny, DataScope.None)).ToArray()).Reason);
        Assert.IsFalse(policy.Merge(operation, []).Allowed);
        Assert.AreEqual(DataScopeMode.All, policy.Merge(operation, grants.Append(
            new PermissionGrant("role:admin", PermissionEffect.Allow, DataScope.All)).ToArray()).Scope.Mode);
    }

    [TestMethod]
    public void Merge_RejectsMalformedConfiguration()
    {
        var policy = new DefaultPermissionMergePolicy();
        var operation = new PermissionAction("read", "查询", true);
        Assert.ThrowsException<PermissionConfigurationException>(() => policy.Merge(operation,
            [new("bad", PermissionEffect.Allow, new(DataScopeMode.Restricted, []))]));
        Assert.ThrowsException<PermissionConfigurationException>(() => policy.Merge(operation,
            [new("bad", PermissionEffect.Deny, DataScope.All)]));
        Assert.ThrowsException<PermissionConfigurationException>(() => policy.Merge(operation,
            [new("bad", PermissionEffect.Allow, DataScope.None)]));
    }

    [TestMethod]
    public async Task Core_WorksWithoutWebOrEf_AndSupportsCapabilitiesAndCancellation()
    {
        var catalog = new PermissionCatalog(new PermissionResource("orders", "订单", [new("access", "访问"), new("read", "查询", true)]));
        var store = new StubStore(new PermissionGrant("role:sales", PermissionEffect.Allow, DataScope.All));
        var service = new PermissionService(catalog, new EmptySubjectRoleProvider(), store, new DefaultPermissionMergePolicy());
        Assert.IsTrue((await service.GetCapabilitiesAsync(Alice, "orders")).CanAccess);
        Assert.IsFalse((await service.EvaluateAsync(Alice, "missing", "read")).Allowed);
        await Assert.ThrowsExceptionAsync<PermissionDeniedException>(() => service.AuthorizeAsync(Alice, "orders", "unknown"));
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => service.EvaluateAsync(Alice, "orders", "read", new CancellationToken(true)));
        Assert.ThrowsException<PermissionConfigurationException>(() => new PermissionCatalog(new PermissionResource("a", "A", [new("r", "R"), new("r", "R")])));
    }

    [TestMethod]
    public async Task Sqlite_DefaultSevenTables_FilterUnionAndTenant_AndGuardWrites()
    {
        await using var fixture = await Fixture.CreateAsync();
        var db = fixture.Db;
        Assert.AreEqual(7, db.Model.GetEntityTypes().Count(x => x.GetTableName()!.StartsWith("auth_")));
        var service = fixture.Scope.ServiceProvider.GetRequiredService<IPermissionService>();
        var filter = fixture.Scope.ServiceProvider.GetRequiredService<IDataScopeService>();
        Assert.IsTrue((await service.GetCapabilitiesAsync(Alice, "orders")).CanAccess);
        var query = await filter.ApplyAsync(db.Orders, Alice, "orders", "read");
        StringAssert.Contains(query.ToQueryString(), "WHERE");
        CollectionAssert.AreEqual(new[] { 1, 2 }, await query.OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync());
        Assert.AreEqual(30d, await query.SumAsync(x => (double)x.Amount));
        var export = await filter.ApplyAsync(db.Orders, Alice, "orders", "export");
        CollectionAssert.AreEqual(new[] { 1, 2 }, await export.OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync());
        await filter.AuthorizeResourceAsync(db.Orders, x => x.Id == 1, Alice, "orders", "update");
        await Assert.ThrowsExceptionAsync<PermissionDeniedException>(() => filter.AuthorizeResourceAsync(db.Orders, x => x.Id == 2, Alice, "orders", "update"));
        await filter.AuthorizeBatchAsync(db.Orders, x => x.Id, new[] { 1, 1, 2 }, Alice, "orders", "read");
        await Assert.ThrowsExceptionAsync<PermissionDeniedException>(() => filter.AuthorizeBatchAsync(db.Orders, x => x.Id, new[] { 1, 3 }, Alice, "orders", "read"));
        await Assert.ThrowsExceptionAsync<PermissionDeniedException>(() => filter.AuthorizeBatchAsync(db.Orders, x => x.Id, new[] { 1, 99 }, Alice, "orders", "read"));
        var update = await filter.ApplyAsync(db.Orders, Alice, "orders", "update");
        Assert.AreEqual(0, await update.Where(x => x.Id == 2).ExecuteUpdateAsync(s => s.SetProperty(x => x.Amount, 999m)));
        Assert.AreEqual(1, await update.Where(x => x.Id == 1).ExecuteUpdateAsync(s => s.SetProperty(x => x.Amount, 11m)));
    }

    [TestMethod]
    public async Task Sqlite_AllStillRespectsTenantAndMandatoryPredicates()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Db.Add(new PermissionSubjectGrantEntity
        {
            TenantId = "t1",
            SubjectId = "alice",
            ActionId = fixture.ReadId,
            ScopeMode = DataScopeMode.All
        });
        await fixture.Db.SaveChangesAsync();
        var filter = fixture.Scope.ServiceProvider.GetRequiredService<IDataScopeService>();
        var query = await filter.ApplyAsync(fixture.Db.Orders, Alice, "orders", "read");
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, await query.OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync());
        // 第四条是另一租户，第五条为软删除；All 仍不能获取。
        Assert.AreEqual(3, await query.CountAsync());
        Assert.IsFalse((await fixture.Scope.ServiceProvider.GetRequiredService<IPermissionService>()
            .EvaluateAsync(Alice with { TenantId = "t2" }, "orders", "read")).Allowed);
    }

    [TestMethod]
    public async Task Sqlite_RevocationAndDisabledRolesTakeEffectWithoutCache()
    {
        await using var fixture = await Fixture.CreateAsync();
        var service = fixture.Scope.ServiceProvider.GetRequiredService<IPermissionService>();
        var role = await fixture.Db.Set<PermissionRoleEntity>().SingleAsync(x => x.RoleId == "sales");
        role.Enabled = false;
        await fixture.Db.SaveChangesAsync();
        Assert.IsFalse((await service.EvaluateAsync(Alice, "orders", "update")).Allowed);
        fixture.Db.Add(new PermissionSubjectGrantEntity
        {
            TenantId = "t1",
            SubjectId = "alice",
            ActionId = fixture.ReadId,
            Effect = PermissionEffect.Deny,
            ScopeMode = DataScopeMode.None
        });
        await fixture.Db.SaveChangesAsync();
        Assert.AreEqual("ExplicitDeny", (await service.EvaluateAsync(Alice, "orders", "read")).Reason);
    }

    [TestMethod]
    public async Task Sqlite_RejectsUnknownRulesMissingMappingsAndInvalidParameters()
    {
        await using var fixture = await Fixture.CreateAsync();
        var filter = fixture.Scope.ServiceProvider.GetRequiredService<IDataScopeService>();
        var clause = await fixture.Db.Set<PermissionGrantScopeEntity>().SingleAsync(x => x.RuleCode == "departments"
            && fixture.Db.Set<PermissionRoleGrantEntity>().Any(g => g.Id == x.RoleGrantId && g.ActionId == fixture.ReadId));
        clause.RuleCode = "unknown";
        await fixture.Db.SaveChangesAsync();
        await Assert.ThrowsExceptionAsync<PermissionConfigurationException>(() => filter.ApplyAsync(fixture.Db.Orders, Alice, "orders", "read"));
        clause.RuleCode = "departments";
        clause.ParametersJson = "{\"values\":42}";
        await fixture.Db.SaveChangesAsync();
        await Assert.ThrowsExceptionAsync<PermissionConfigurationException>(() => filter.ApplyAsync(fixture.Db.Orders, Alice, "orders", "read"));
        await Assert.ThrowsExceptionAsync<PermissionConfigurationException>(() => filter.ApplyAsync(fixture.Db.Orders, Alice, "orders", "access"));
        await Assert.ThrowsExceptionAsync<PermissionConfigurationException>(() => filter.ApplyAsync(fixture.Db.Orders.Select(x => new OtherOrder { Id = x.Id }), Alice, "orders", "update"));
    }

    [TestMethod]
    public async Task Sqlite_ExternalRolesNeedNoDuplicateRoleTables()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddDbContext<ExternalDb>(o => o.UseSqlite(connection));
        services.AddSimpleAuthorizationStore<ExternalDb>(useBuiltInRoles: false);
        services.AddScoped<ISubjectRoleProvider, ExternalRoles>();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ExternalDb>();
        await db.Database.EnsureCreatedAsync();
        Assert.AreEqual(5, db.Model.GetEntityTypes().Count());
        var resource = new PermissionResourceEntity { Code = "orders", Name = "订单" };
        var action = new PermissionActionEntity { ResourceId = resource.Id, Code = "access", Name = "访问" };
        db.AddRange(resource, action, new PermissionRoleGrantEntity { TenantId = "t1", RoleId = "external-1001", ActionId = action.Id });
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<IPermissionService>();
        Assert.IsTrue((await service.EvaluateAsync(Alice, "orders", "access")).Allowed);
        Assert.IsFalse((await service.EvaluateAsync(Alice with { Id = "bob" }, "orders", "access")).Allowed);
        Assert.IsFalse((await service.EvaluateAsync(Alice with { TenantId = "t2" }, "orders", "access")).Allowed);
    }

    [TestMethod]
    public async Task Sqlite_ScopeOwnerConstraintRejectsInvalidRows()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Db.Add(new PermissionGrantScopeEntity { RuleCode = "owner" });
        await Assert.ThrowsExceptionAsync<DbUpdateException>(() => fixture.Db.SaveChangesAsync());
    }

    [TestMethod]
    public async Task Sqlite_CustomAssociationRuleTranslatesToExists()
    {
        await using var fixture = await Fixture.CreateAsync();
        var clause = await fixture.Db.Set<PermissionGrantScopeEntity>().SingleAsync(x => x.RuleCode == "departments"
            && fixture.Db.Set<PermissionRoleGrantEntity>().Any(g => g.Id == x.RoleGrantId && g.ActionId == fixture.ReadId));
        clause.RuleCode = "same-department";
        await fixture.Db.SaveChangesAsync();
        var filter = fixture.Scope.ServiceProvider.GetRequiredService<IDataScopeService>();
        var query = await filter.ApplyAsync(fixture.Db.Orders, Alice, "orders", "read");
        StringAssert.Contains(query.ToQueryString(), "EXISTS");
        CollectionAssert.AreEqual(new[] { 1 }, await query.Select(x => x.Id).ToArrayAsync());
    }

    [TestMethod]
    public async Task DataScope_RequiresTenantMappingEvenForAll()
    {
        await using var fixture = await Fixture.CreateAsync();
        var services = new ServiceCollection();
        services.AddSimpleAuthorizationEntityFrameworkCore();
        services.AddSingleton<IPermissionDefinitionProvider>(new PermissionCatalog(
            new PermissionResource("orders", "订单", [new("read", "查询", true)])));
        services.AddSingleton<IPermissionGrantStore>(new StubStore(new PermissionGrant("all", PermissionEffect.Allow, DataScope.All)));
        services.AddDataScope<Order>("orders", _ => new DataScopeMapping<Order>().Owner("owner", x => x.OwnerId));
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var filter = scope.ServiceProvider.GetRequiredService<IDataScopeService>();
        await Assert.ThrowsExceptionAsync<PermissionConfigurationException>(() => filter.ApplyAsync(fixture.Db.Orders, Alice, "orders", "read"));
    }

    [TestMethod]
    public async Task Sqlite_EmptyValuesMatchNoRows_AndDisabledActionsAreDenied()
    {
        await using var fixture = await Fixture.CreateAsync();
        var role = await fixture.Db.Set<PermissionRoleEntity>().SingleAsync(x => x.RoleId == "sales");
        role.Enabled = false;
        var clause = await fixture.Db.Set<PermissionGrantScopeEntity>().SingleAsync(x => x.RuleCode == "departments"
            && fixture.Db.Set<PermissionRoleGrantEntity>().Any(g => g.Id == x.RoleGrantId && g.ActionId == fixture.ReadId));
        clause.ParametersJson = "{\"values\":[]}";
        await fixture.Db.SaveChangesAsync();
        var filter = fixture.Scope.ServiceProvider.GetRequiredService<IDataScopeService>();
        var query = await filter.ApplyAsync(fixture.Db.Orders, Alice, "orders", "read");
        Assert.AreEqual(0, await query.CountAsync());
        var action = await fixture.Db.Set<PermissionActionEntity>().SingleAsync(x => x.Id == fixture.ReadId);
        action.Enabled = false;
        await fixture.Db.SaveChangesAsync();
        await Assert.ThrowsExceptionAsync<PermissionDeniedException>(() => filter.ApplyAsync(fixture.Db.Orders, Alice, "orders", "read"));
    }

    [TestMethod]
    public async Task Web_AuthenticationPermissionAndNamedPoliciesWorkTogether()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TestAuthentication>("test", _ => { });
        builder.Services.AddSingleton<IPermissionDefinitionProvider>(new PermissionCatalog(
            new PermissionResource("orders", "订单", [new("access", "访问"), new("export", "导出")])));
        builder.Services.AddSingleton<IPermissionGrantStore>(new UserStore());
        builder.Services.AddSimpleAuthorizationAspNetCore(o => o.RequireTenantId = true);
        builder.Services.AddAuthorization(o => o.AddPolicy("named", p => p.RequireClaim("named", "yes")));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/page", () => "ok").RequirePermission("orders", "access");
        app.MapGet("/export", () => "ok").RequirePermission("orders", "export");
        app.MapGet("/named", () => "ok").RequireAuthorization("named");
        app.MapSimplePermissionCapabilities();
        await app.StartAsync();
        using var client = app.GetTestClient();
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await client.GetAsync("/page")).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-User", "alice");
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/page")).StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, (await client.GetAsync("/export")).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/named")).StatusCode);
        var capabilities = await client.GetStringAsync("/permissions/orders");
        StringAssert.Contains(capabilities, "\"canAccess\":true");
        client.DefaultRequestHeaders.Remove("X-Test-User");
        client.DefaultRequestHeaders.Add("X-Test-User", "bob");
        Assert.AreEqual(HttpStatusCode.Forbidden, (await client.GetAsync("/page")).StatusCode);
    }

    [TestMethod]
    public void Web_SubjectClaimsCannotBeCombinedAcrossIdentities()
    {
        var accessor = new ClaimsPermissionSubjectAccessor(new Microsoft.AspNetCore.Http.HttpContextAccessor(),
            Options.Create(new PermissionIdentityOptions { RequireTenantId = true }));
        var principal = new ClaimsPrincipal(new[]
        {
            new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "alice") }, "first"),
            new ClaimsIdentity(new[] { new Claim("tenant_id", "t1") }, "second")
        });
        Assert.IsNull(accessor.GetSubject(principal));
    }

    private static PermissionGrant Restricted<T>(string source, string rule, T parameters) =>
        new(source, PermissionEffect.Allow, new(DataScopeMode.Restricted, [DataScopeClause.Create(rule, parameters)]));

    private sealed class StubStore(params PermissionGrant[] grants) : IPermissionGrantStore
    {
        public Task<IReadOnlyCollection<PermissionGrant>> GetGrantsAsync(PermissionSubject subject, IReadOnlyCollection<string> roleIds,
            string resource, string action, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyCollection<PermissionGrant>>(grants);
    }

    private sealed class UserStore : IPermissionGrantStore
    {
        public Task<IReadOnlyCollection<PermissionGrant>> GetGrantsAsync(PermissionSubject subject, IReadOnlyCollection<string> roleIds,
            string resource, string action, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyCollection<PermissionGrant>>(
                subject.Id == "alice" && action == "access" ? [new("direct", PermissionEffect.Allow, DataScope.All)] : []);
    }

    private sealed class ExternalRoles : ISubjectRoleProvider
    {
        public Task<IReadOnlyCollection<string>> GetRoleIdsAsync(PermissionSubject subject, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<string>>(subject.Id == "alice" && subject.TenantId == "t1" ? ["external-1001"] : []);
    }

    public sealed class TestAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var id = Request.Headers["X-Test-User"].ToString();
            if (id.Length == 0) return Task.FromResult(AuthenticateResult.NoResult());
            var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, id), new Claim("tenant_id", "t1"), new Claim("named", "yes") }, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    public sealed class Order
    {
        public int Id { get; set; }
        public string TenantId { get; set; } = "";
        public string OwnerId { get; set; } = "";
        public string DepartmentId { get; set; } = "";
        public decimal Amount { get; set; }
        public bool Deleted { get; set; }
    }
    private sealed class OtherOrder { public int Id { get; set; } }

    public sealed class TestDb(DbContextOptions<TestDb> options) : DbContext(options)
    {
        public DbSet<Order> Orders => Set<Order>();
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddSimpleAuthorization();
    }

    public sealed class ExternalDb(DbContextOptions<ExternalDb> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddSimpleAuthorization(includeRoles: false);
    }

    private sealed class Fixture(SqliteConnection connection, ServiceProvider provider, AsyncServiceScope scope, Guid readId) : IAsyncDisposable
    {
        public AsyncServiceScope Scope { get; } = scope;
        public TestDb Db => Scope.ServiceProvider.GetRequiredService<TestDb>();
        public Guid ReadId { get; } = readId;

        public static async Task<Fixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var services = new ServiceCollection();
            services.AddDbContext<TestDb>(o => o.UseSqlite(connection));
            services.AddSimpleAuthorizationStore<TestDb>();
            services.AddDataScope<Order>("orders", provider =>
            {
                var context = provider.GetRequiredService<TestDb>();
                return new DataScopeMapping<Order>()
                    .Tenant(x => x.TenantId).Require(_ => x => !x.Deleted)
                    .Owner("owner", x => x.OwnerId).Values("departments", x => x.DepartmentId)
                    .Rule("same-department", (subject, _) => order => context.Orders.Any(other =>
                        other.TenantId == subject.TenantId && other.OwnerId == subject.Id
                        && other.DepartmentId == order.DepartmentId));
            });
            var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TestDb>();
            await db.Database.EnsureCreatedAsync();
            var resource = new PermissionResourceEntity { Code = "orders", Name = "订单" };
            var access = new PermissionActionEntity { ResourceId = resource.Id, Code = "access", Name = "访问" };
            var read = new PermissionActionEntity { ResourceId = resource.Id, Code = "read", Name = "查询", ScopeRequired = true };
            var export = new PermissionActionEntity { ResourceId = resource.Id, Code = "export", Name = "导出", ScopeRequired = true };
            var update = new PermissionActionEntity { ResourceId = resource.Id, Code = "update", Name = "修改", ScopeRequired = true };
            db.AddRange(resource, access, read, export, update);
            foreach (var role in new[] { "sales", "finance" })
            {
                db.Add(new PermissionRoleEntity { TenantId = "t1", RoleId = role, Code = role, Name = role });
                db.Add(new PermissionSubjectRoleEntity { TenantId = "t1", SubjectId = "alice", RoleId = role });
                db.Add(new PermissionRoleGrantEntity { TenantId = "t1", RoleId = role, ActionId = access.Id });
                foreach (var action in new[] { read, export, update })
                {
                    if (action == update && role != "sales") continue;
                    var grant = new PermissionRoleGrantEntity { TenantId = "t1", RoleId = role, ActionId = action.Id, ScopeMode = DataScopeMode.Restricted };
                    db.Add(grant);
                    db.Add(new PermissionGrantScopeEntity
                    {
                        RoleGrantId = grant.Id,
                        RuleCode = role == "sales" ? "owner" : "departments",
                        ParametersJson = role == "sales" ? "{}" : "{\"values\":[\"d2\"]}"
                    });
                }
            }
            db.AddRange(
                new Order { Id = 1, TenantId = "t1", OwnerId = "alice", DepartmentId = "d1", Amount = 10 },
                new Order { Id = 2, TenantId = "t1", OwnerId = "bob", DepartmentId = "d2", Amount = 20 },
                new Order { Id = 3, TenantId = "t1", OwnerId = "bob", DepartmentId = "d3", Amount = 30 },
                new Order { Id = 4, TenantId = "t2", OwnerId = "alice", DepartmentId = "d2", Amount = 40 },
                new Order { Id = 5, TenantId = "t1", OwnerId = "alice", DepartmentId = "d1", Amount = 50, Deleted = true });
            await db.SaveChangesAsync();
            return new(connection, provider, scope, read.Id);
        }

        public async ValueTask DisposeAsync()
        {
            await Scope.DisposeAsync();
            await provider.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
