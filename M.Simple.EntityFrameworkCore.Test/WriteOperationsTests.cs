using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.EntityFrameworkCore.Test;

[TestClass]
public sealed class WriteOperationsTests
{
    private SqliteConnection _connection = null!;
    private ServiceProvider _provider = null!;
    private IServiceScope _scope = null!;
    private TestContext Db => _scope.ServiceProvider.GetRequiredService<TestContext>();
    private ISimpleBasicRepository<Product, long> Products => _scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<Product, long>>();
    private IUnitOfWork Work => _scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

    [TestInitialize]
    public async Task Initialize()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddDbContext<TestContext>(o => o.UseSqlite(_connection));
        services.AddSimpleEfCore<TestContext>();
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
        await Db.Database.EnsureCreatedAsync();
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        _scope.Dispose();
        await _provider.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [TestMethod]
    public async Task UpdateAndUpdateRange_RequireSaveAndReuseTrackedInstance()
    {
        var first = new Product { Name = "first", Price = 1 };
        var second = new Product { Name = "second", Price = 2 };
        Products.AddRange([first, second]);
        await Work.SaveChangesAsync();
        Products.Update(new Product { Id = first.Id, Name = "updated", Price = 3, Status = ProductStatus.Ready });
        Assert.AreEqual("first", (await Products.GetByKeyAsync(first.Id))!.Name);
        Assert.AreEqual("updated", first.Name);
        Assert.AreEqual(2, Db.ChangeTracker.Entries().Count());
        Db.Entry(second).State = EntityState.Detached;
        Products.UpdateRange([new Product { Id = second.Id, Name = "range", Price = 4 }]);
        await Work.SaveChangesAsync();
        Assert.AreEqual("updated", (await Products.GetByKeyAsync(first.Id))!.Name);
        Assert.AreEqual("range", (await Products.GetByKeyAsync(second.Id))!.Name);
        Assert.AreEqual(ProductStatus.Ready, (await Products.GetByKeyAsync(first.Id))!.Status);
        Assert.ThrowsException<ArgumentException>(() => Products.Update(new Product()));
        var unsaved = new Product { Name = "unsaved" };
        Products.Add(unsaved);
        Assert.ThrowsException<ArgumentException>(() => Products.Update(unsaved));
    }

    [TestMethod]
    public async Task ExecuteOperations_AreImmediateRespectPredicateAndParticipateInTransaction()
    {
        var first = new Product { Name = "keep", Enabled = true };
        Products.AddRange([first, new Product { Name = "remove" }]);
        await Work.SaveChangesAsync();
        await Work.BeginTransactionAsync();
        Assert.AreEqual(1, await Products.ExecuteUpdateAsync(p => p.Enabled, s => s.SetProperty(p => p.Name, "changed")));
        Assert.AreEqual("keep", first.Name); // Immediate SQL does not synchronize tracked entities.
        Assert.AreEqual("changed", (await Products.GetByKeyAsync(first.Id))!.Name);
        Assert.AreEqual(1, await Products.ExecuteDeleteAsync(p => !p.Enabled));
        Assert.AreEqual(0, await Products.ExecuteDeleteAsync(p => p.Id < 0));
        await Work.RollbackTransactionAsync();
        Assert.AreEqual(2, await Products.CountAsync());
        Assert.AreEqual("keep", (await Products.GetByKeyAsync(first.Id))!.Name);
    }

}
