using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.EntityFrameworkCore.Test;

[TestClass]
public class CompositeRepositoryTests
{
    [TestMethod]
    public async Task CompositeCrudMatchesEveryKeyAndSharesUnitOfWork()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddDbContext<CompositeContext>(o => o.UseSqlite(connection));
        services.AddSimpleEfCore<CompositeContext>();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true, ValidateScopes = true
        });
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CompositeContext>();
        await db.Database.EnsureCreatedAsync();
        var rows = scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<Detail>>();
        Assert.AreSame(rows, scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<Detail>>());
        var singles = scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<Single>>();
        var resolvedSingles = scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<Single>>();
        var work = scope.ServiceProvider.GetRequiredService<ISimpleUnitOfWork>();
        rows.AddRange([
            new() { OrderId = 1, ProductId = 10, Name = "a" },
            new() { OrderId = 1, ProductId = 20, Name = "b" },
            new() { OrderId = 2, ProductId = 10, Name = "c" },
            new() { OrderId = 9, ProductId = 10, Name = "hidden" }]);
        var single = new Single { Name = "single" };
        singles.Add(single);
        await work.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.AreEqual(3, await rows.CountAsync());
        Assert.IsNull(await rows.FindAsync(x => x.OrderId == 9));
        Assert.IsNotNull(await resolvedSingles.FindAsync(x => x.Id == single.Id));
        Assert.AreEqual(0, db.ChangeTracker.Entries().Count());

        var tracked = await rows.FindAsync(x => x.OrderId == 1 && x.ProductId == 20, tracking: true);
        rows.Update(new Detail { OrderId = 1, ProductId = 20, Name = "updated" });
        Assert.AreEqual("updated", tracked!.Name);
        rows.UpdateProperties(new Detail { OrderId = 1, ProductId = 20, Name = "partial" }, x => x.Name);
        Assert.AreEqual("partial", tracked.Name);
        Assert.ThrowsException<ArgumentException>(() => rows.UpdateProperties(
            new Detail { OrderId = 1, ProductId = 20 }, x => x.ProductId));
        await work.SaveChangesAsync();
        Assert.AreEqual("a", (await rows.FindAsync(x => x.OrderId == 1 && x.ProductId == 10))!.Name);
        Assert.AreEqual("c", (await rows.FindAsync(x => x.OrderId == 2 && x.ProductId == 10))!.Name);

        await work.BeginTransactionAsync();
        rows.RemoveRange([new Detail { OrderId = 1, ProductId = 20 }, new Detail { OrderId = 2, ProductId = 10 }]);
        await work.SaveChangesAsync();
        Assert.AreEqual(1, await rows.CountAsync());
        await work.RollbackTransactionAsync();
        Assert.AreEqual(3, await rows.CountAsync());

        rows.UpdateRange([
            new Detail { OrderId = 1, ProductId = 10, Name = "range-a" },
            new Detail { OrderId = 2, ProductId = 10, Name = "range-c" }]);
        await work.SaveChangesAsync();
        Assert.AreEqual(2, await rows.CountAsync(x => x.Name.StartsWith("range")));
        Assert.AreEqual(1, await rows.ExecuteUpdateAsync(x => x.OrderId == 1 && x.ProductId == 20,
            setters => setters.SetProperty(x => x.Name, "direct")));
        Assert.AreEqual(1, await rows.ExecuteDeleteAsync(x => x.OrderId == 1 && x.ProductId == 20));
        Assert.AreEqual(2, await rows.CountAsync());

        Assert.AreEqual(2, await rows.ExecuteUpdateAsync(x => true,
            setters => setters.SetProperty(x => x.Name, "visible-only")));
        Assert.AreEqual("hidden", (await rows.Query().IgnoreQueryFilters()
            .SingleAsync(x => x.OrderId == 9)).Name);
        Assert.AreEqual(2, await rows.ExecuteDeleteAsync(x => true));
        Assert.AreEqual(1, await rows.Query().IgnoreQueryFilters().CountAsync());

        Assert.IsTrue(typeof(SimpleBasicRepository<>).IsSealed);
    }

    public sealed class Detail
    {
        public int OrderId { get; set; }
        public int ProductId { get; set; }
        public string Name { get; set; } = "";
    }

    public sealed class Single
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }
    public sealed class CompositeContext(DbContextOptions<CompositeContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Detail>().HasKey(x => new { x.OrderId, x.ProductId });
            modelBuilder.Entity<Detail>().HasQueryFilter(x => x.OrderId != 9);
            modelBuilder.Entity<Single>();
        }
    }
}
