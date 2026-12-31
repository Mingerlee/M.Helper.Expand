using M.Simple.EntityFrameworkCore.DataFiltering;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.EntityFrameworkCore.DataFiltering.Test;

[TestClass]
public sealed class DataFilteringTests
{
    [TestMethod]
    public void Overlaps_FiltersCollectionValues()
    {
        var orders = new[]
        {
            new Order { Id = 1, DepartmentIds = ["D1"] },
            new Order { Id = 2, DepartmentIds = ["D2", "D3"] },
            new Order { Id = 3, DepartmentIds = [] },
            new Order { Id = 4, DepartmentIds = null! }
        }.AsQueryable();
        var map = new DataFilterMapping<Order>().Collection("departments", x => x.DepartmentIds);
        var scope = DataFilterScope.Restricted(DataFilter.Overlaps("departments", new[] { "D2" }));

        CollectionAssert.AreEqual(new[] { 2L }, orders.WhereDataScope(scope, map).Select(x => x.Id).ToArray());
    }

    [TestMethod]
    public void DynamicPath_AndGroups_AreApplied()
    {
        var orders = new[]
        {
            new Order { Id = 1, DepartmentIds = ["D1"], ProductIds = [7] },
            new Order { Id = 2, DepartmentIds = ["D2"], ProductIds = [8] },
            new Order { Id = 3, DepartmentIds = ["D3"], ProductIds = [7] }
        }.AsQueryable();
        var map = new DataFilterMapping<Order>()
            .Collection<string>("departments", "DepartmentIds")
            .Collection<int>("products", "ProductIds");
        var scope = DataFilterScope.Restricted(DataFilter.Or(
            DataFilter.Overlaps("departments", new[] { "D2" }),
            DataFilter.Overlaps("products", new[] { 7 })));

        CollectionAssert.AreEqual(new[] { 1L, 2L, 3L }, orders.WhereDataScope(scope, map).Select(x => x.Id).ToArray());
    }

    [TestMethod]
    public async Task Provider_SuppliesRuntimeScope()
    {
        var map = new DataFilterMapping<Order>().Collection("departments", x => x.DepartmentIds);
        var provider = new FixedScopeProvider(DataFilterScope.Restricted(DataFilter.Overlaps("departments", new[] { "D1" })));
        var rows = await new[] { new Order { Id = 1, DepartmentIds = ["D1"] }, new Order { Id = 2, DepartmentIds = ["D2"] } }
            .AsQueryable().WhereDataScopeAsync(provider, new DataFilterContext("alice", "orders", "read"), map);

        CollectionAssert.AreEqual(new[] { 1L }, rows.Select(x => x.Id).ToArray());
        Assert.AreEqual("orders", provider.Context!.Resource);
    }

    [DataTestMethod]
    [DataRow(DataFilterOperator.Overlaps, "1,2")]
    [DataRow(DataFilterOperator.CoveredBy, "1")]
    [DataRow(DataFilterOperator.ContainsAll, "")]
    public async Task Sqlite_CollectionFilterRunsInDatabase(DataFilterOperator op, string expected)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<FilterDbContext>().UseSqlite(connection).Options;
        await using var db = new FilterDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.Orders.AddRange(new Order { Id = 1, DepartmentIds = ["D1"] }, new Order { Id = 2, DepartmentIds = ["D2", "D3"] },
            new Order { Id = 3, DepartmentIds = [] }, new Order { Id = 4, DepartmentIds = null });
        await db.SaveChangesAsync();

        var mapping = DataFilterMap.For<Order>().Collection("departments", x => x.DepartmentIds);
        var query = db.Orders.WhereDataScope(DataFilterScope.Restricted(new DataFilterCondition("departments", op, new object?[] { "D1", "D2" })), mapping);
        StringAssert.Contains(query.ToQueryString(), "json_each");
        var ids = await query.OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync();
        Assert.AreEqual(expected, string.Join(",", ids));
        Assert.AreEqual(ids.Length, await query.CountAsync());
        Assert.AreEqual(ids.FirstOrDefault(), await query.OrderBy(x => x.Id).Select(x => x.Id).Take(1).FirstOrDefaultAsync());
        Assert.AreEqual(0, await db.Orders.WhereDataScope(DataFilterScope.Restricted(
            new DataFilterCondition("departments", op, [])), mapping).CountAsync());
    }

    [TestMethod]
    public async Task Sqlite_QueryPermissionSourcesAreNotMaterialized()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new FilterDbContext(new DbContextOptionsBuilder<FilterDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        db.Orders.AddRange(new Order { Id = 1, DepartmentIds = ["D1"] }, new Order { Id = 2, DepartmentIds = ["D2", "D3"] });
        db.Grants.AddRange(new Grant { Id = 1, Subject = "alice", DepartmentId = "D2" }, new Grant { Id = 2, Subject = "bob", DepartmentId = "D1" });
        await db.SaveChangesAsync();
        var map = DataFilterMap.For<Order>().Collection("departments", "DepartmentIds").Field("id", x => x.Id);
        var allowed = db.Grants.Where(x => x.Subject == "alice").Select(x => x.DepartmentId);
        var query = db.Orders.WhereDataScope(DataFilterScope.Restricted(DataFilter.OverlapsQuery("departments", allowed)), map);
        StringAssert.Contains(query.ToQueryString(), "Grants");
        CollectionAssert.AreEqual(new[] { 2L }, await query.Select(x => x.Id).ToArrayAsync());
        var scalar = db.Orders.WhereDataScope(DataFilterScope.Restricted(DataFilter.InQuery("id", db.Grants.Where(x => x.Subject == "alice").Select(x => (long)x.Id))), map);
        CollectionAssert.AreEqual(new[] { 1L }, await scalar.Select(x => x.Id).ToArrayAsync());
    }

    [TestMethod]
    public void MappingAndScope_CanBeBuiltFromConfiguration()
    {
        var mapping = DataFilterMapping<Order>.FromJson("""[{"name":"departments","path":"DepartmentIds","kind":"collection"}]""");
        var rows = new[] { new Order { Id = 1, DepartmentIds = ["D1"] } }.AsQueryable();
        var scope = DataFilterScope.Restricted(DataFilter.Overlaps("departments", new[] { "D1" }));
        Assert.AreEqual(1, rows.WhereDataScope(scope, mapping).Count());
    }

    [TestMethod]
    public void EmptyValues_MatchNothing_AndUnknownMappingFailsClosed()
    {
        var orders = new[] { new Order { Id = 1, DepartmentIds = ["D1"] } }.AsQueryable();
        var map = new DataFilterMapping<Order>().Collection("departments", x => x.DepartmentIds);
        var empty = DataFilterScope.Restricted(DataFilter.Overlaps("departments", Array.Empty<string>()));
        Assert.AreEqual(0, orders.WhereDataScope(empty, map).Count());

        var invalid = DataFilterScope.Restricted(DataFilter.Overlaps("unknown", new[] { "D1" }));
        Assert.ThrowsException<InvalidOperationException>(() => orders.WhereDataScope(invalid, map).Count());
    }

    private sealed class Order
    {
        public long Id { get; set; }
        public List<string>? DepartmentIds { get; set; } = [];
        public List<int>? ProductIds { get; set; } = [];
    }

    private sealed class FilterDbContext(DbContextOptions<FilterDbContext> options) : DbContext(options)
    {
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<Grant> Grants => Set<Grant>();
    }

    private sealed class Grant
    {
        public int Id { get; set; }
        public string Subject { get; set; } = "";
        public string DepartmentId { get; set; } = "";
    }

    private sealed class FixedScopeProvider(DataFilterScope scope) : IDataFilterScopeProvider
    {
        public DataFilterContext? Context { get; private set; }
        public Task<DataFilterScope> GetScopeAsync(DataFilterContext context, CancellationToken cancellationToken = default)
        {
            Context = context;
            return Task.FromResult(scope);
        }
    }
}
