using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.EntityFrameworkCore.Test;

[TestClass]
public class AsyncAddTests
{
    [TestMethod]
    public async Task AsyncAddsUseAsyncGeneratorsAndWaitForSave()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddDbContext<TestContext>(options => options.UseSqlite(connection));
        services.AddSimpleEfCore<TestContext>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestContext>();
        await db.Database.EnsureCreatedAsync();
        var repository = scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<Record>>();
        var first = new Record();
        await repository.AddAsync(first);
        await repository.AddRangeAsync(new[] { new Record(), new Record() });
        Assert.AreEqual(3, db.ChangeTracker.Entries().Count());
        Assert.IsTrue(first.Id > 0);
        Assert.AreEqual(0, await repository.CountAsync());
        await scope.ServiceProvider.GetRequiredService<ISimpleUnitOfWork>().SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.AreEqual(3, await repository.CountAsync());
    }

    [TestMethod]
    public async Task AsyncAddsForwardCancellationToValueGenerator()
    {
        await using var db = new TestContext(new DbContextOptionsBuilder<TestContext>()
            .UseSqlite("Data Source=:memory:").Options);
        var repository = new SimpleBasicRepository<Record>(new Accessor(db));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var single = await Assert.ThrowsExceptionAsync<OperationCanceledException>(
            () => repository.AddAsync(new Record(), cancellation.Token));
        Assert.AreEqual(cancellation.Token, single.CancellationToken);
        var multiple = await Assert.ThrowsExceptionAsync<OperationCanceledException>(
            () => repository.AddRangeAsync(new[] { new Record() }, cancellation.Token));
        Assert.AreEqual(cancellation.Token, multiple.CancellationToken);
    }

    private sealed class Accessor(DbContext context) : ISimpleDbContext
    {
        public DbContext Context => context;
    }

    public sealed class Record { public int Id { get; set; } }

    public sealed class TestContext(DbContextOptions<TestContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Record>().Property(x => x.Id)
                .HasValueGenerator<AsyncKeyGenerator>().ValueGeneratedOnAdd();
    }

    public sealed class AsyncKeyGenerator : ValueGenerator<int>
    {
        private int _next;
        public override bool GeneratesTemporaryValues => false;
        public override int Next(EntityEntry entry) => throw new InvalidOperationException("Use the async generator.");
        public override ValueTask<int> NextAsync(EntityEntry entry, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(Interlocked.Increment(ref _next));
        }
    }
}
