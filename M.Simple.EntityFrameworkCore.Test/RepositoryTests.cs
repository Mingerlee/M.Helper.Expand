using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.EntityFrameworkCore.Test;

[TestClass]
public class RepositoryTests
{
    private SqliteConnection connection = null!;
    private ServiceProvider provider = null!;
    private IServiceScope scope = null!;
    private TestContext Db => scope.ServiceProvider.GetRequiredService<TestContext>();
    private ISimpleBasicRepository<Product> Products => scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<Product>>();
    private ISimpleUnitOfWork Work => scope.ServiceProvider.GetRequiredService<ISimpleUnitOfWork>();

    [TestInitialize]
    public async Task Initialize()
    {
        connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddDbContext<TestContext>(o => o.UseSqlite(connection));
        services.AddSimpleEfCore<TestContext>();
        provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        scope = provider.CreateScope();
        await Db.Database.EnsureCreatedAsync();
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        scope.Dispose();
        await provider.DisposeAsync();
        await connection.DisposeAsync();
    }

    [TestMethod]
    public async Task CrudRequiresSaveAndDefaultsToNoTracking()
    {
        var product = new Product { Name = "original", Price = 12 };
        Products.Add(product);
        Assert.AreEqual(0, await Products.CountAsync());
        await Work.SaveChangesAsync();
        Assert.IsTrue(product.Id > 0);
        Db.ChangeTracker.Clear();
        Assert.IsNotNull(await Products.FindAsync(x => x.Id == product.Id));
        Assert.AreEqual(0, Db.ChangeTracker.Entries().Count());
        var tracked = await Products.FindAsync(x => x.Id == product.Id, true);
        tracked!.Name = "updated";
        await Work.SaveChangesAsync();
        Assert.IsTrue(await Products.AnyAsync(p => p.Name == "updated"));
        Products.Remove((await Products.FindAsync(x => x.Id == product.Id, tracking: true))!);
        Assert.AreEqual(1, await Products.CountAsync());
        await Work.SaveChangesAsync();
        Assert.AreEqual(0, await Products.CountAsync());
        Assert.IsNull(await Products.FindAsync(x => x.Id == product.Id));
    }

    [TestMethod]
    public async Task RepositoriesShareOneUnitOfWork()
    {
        Products.AddRange([new() { Name = "a" }, new() { Name = "b" }]);
        var labels = scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<Label>>();
        var id = Guid.NewGuid();
        labels.Add(new Label { Id = id, Text = "label" });
        await Work.SaveChangesAsync();
        Assert.AreEqual(2, await Products.CountAsync());
        Assert.AreEqual("label", (await labels.FindAsync(x => x.Id == id))!.Text);
        Products.RemoveRange(await Products.FindListAsync());
        await Work.SaveChangesAsync();
        Assert.AreEqual(0, await Products.CountAsync());
    }

    [TestMethod]
    public async Task PartialUpdatePreservesOtherColumns()
    {
        var entity = new Product { Name = "keep", Price = 10 };
        Products.Add(entity);
        await Work.SaveChangesAsync();
        Db.ChangeTracker.Clear();
        Products.UpdateProperties(new Product { Id = entity.Id, Price = 25 }, p => p.Price);
        await Work.SaveChangesAsync();
        var result = await Products.FindAsync(x => x.Id == entity.Id);
        Assert.AreEqual("keep", result!.Name);
        Assert.AreEqual(25m, result.Price);
    }

    [TestMethod]
    public void InvalidPartialUpdateDoesNotAttachEntity()
    {
        var entity = new Product { Id = 1 };
        Assert.ThrowsException<ArgumentException>(() => Products.UpdateProperties(entity, p => p.Price, p => p.Id));
        Assert.ThrowsException<ArgumentException>(() => Products.UpdateProperties(entity, p => p.Name.Length));
        Assert.AreEqual(EntityState.Detached, Db.Entry(entity).State);
    }

    [TestMethod]
    public async Task PartialUpdateCanReuseAlreadyTrackedEntity()
    {
        var entity = new Product { Name = "keep", Price = 10 };
        Products.Add(entity);
        await Work.SaveChangesAsync();
        Products.UpdateProperties(new Product { Id = entity.Id, Price = 30 }, p => p.Price);
        await Work.SaveChangesAsync();
        Assert.AreEqual(30m, entity.Price);
        Assert.AreEqual("keep", entity.Name);
        Assert.AreEqual(1, Db.ChangeTracker.Entries<Product>().Count());
    }

    [TestMethod]
    public async Task RemovingAnUnsavedEntityDoesNotRemoveAnotherTemporaryKey()
    {
        var first = new Product { Name = "keep" };
        var second = new Product { Name = "remove" };
        Products.AddRange([first, second]);
        Products.Remove(second);
        await Work.SaveChangesAsync();
        Assert.AreEqual("keep", (await Products.FindListAsync()).Single().Name);
    }

    [TestMethod]
    public async Task PageSupportsFilteringProjectionAndEmptyPages()
    {
        Products.AddRange(Enumerable.Range(1, 7).Select(i => new Product { Name = "p" + i, Enabled = i > 2 }));
        await Work.SaveChangesAsync();
        var query = Products.Query().WhereIf(true, p => p.Enabled).WhereIf(false, p => false)
            .OrderBy(p => p.Id).Select(p => p.Name);
        var page = await query.ToPageAsync(2, 2);
        Assert.AreEqual(5, page.TotalCount);
        Assert.AreEqual(3L, page.TotalPages);
        CollectionAssert.AreEqual(new[] { "p5", "p6" }, page.Items.ToArray());
        Assert.AreEqual(0, (await query.ToPageAsync(10, 2)).Items.Count);
        await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => query.ToPageAsync(0));
        await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => query.ToPageAsync(1, 201));
        Assert.AreEqual(7, (await Products.Query().OrderBy(p => p.Id).ToPageAsync(1, 300,
            options: new SimpleEfCoreOptions { MaxPageSize = 300 })).Items.Count);
        await Assert.ThrowsExceptionAsync<OverflowException>(() => query.ToPageAsync(int.MaxValue, 200));
    }

    [TestMethod]
    public async Task QueryHonorsCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => Products.CountAsync(cancellationToken: cts.Token));
    }

    [TestMethod]
    public void DuplicateContextRegistrationIsRejected()
    {
        var services = new ServiceCollection();
        services.AddSimpleEfCore<TestContext>();
        Assert.ThrowsException<InvalidOperationException>(() => services.AddSimpleEfCore<TestContext>());
    }

}

public enum ProductStatus { Draft, Ready }
public sealed class Product
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public bool Enabled { get; set; }
    public ProductStatus Status { get; set; }
}
public sealed class Label
{
    public Guid Id { get; set; }
    public string Text { get; set; } = "";
}
public sealed class TestContext(DbContextOptions<TestContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().ToTable("ef_test_products");
        modelBuilder.Entity<Product>().Property(p => p.Name).HasMaxLength(100);
        modelBuilder.Entity<Product>().Property(p => p.Price).HasPrecision(18, 2);
        modelBuilder.Entity<Product>().Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        modelBuilder.Entity<Label>().ToTable("ef_test_labels");
        modelBuilder.Entity<Label>().Property(p => p.Id).ValueGeneratedNever();
        modelBuilder.Entity<Label>().Property(p => p.Text).HasMaxLength(100);
    }
}
