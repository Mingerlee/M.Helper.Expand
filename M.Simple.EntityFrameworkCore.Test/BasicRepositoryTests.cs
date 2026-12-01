using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.EntityFrameworkCore.Test;

[TestClass]
public class BasicRepositoryTests
{
    [TestMethod]
    public async Task RepositoriesShareContextAndSupportPredicateOperations()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddDbContext<ShortKeyContext>(options => options.UseSqlite(connection));
        services.AddSimpleEfCore<ShortKeyContext>();
        await using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShortKeyContext>();
        await db.Database.EnsureCreatedAsync();

        ISimpleBasicRepository<IntRecord> GetInts() => scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<IntRecord>>();
        ISimpleBasicRepository<LongRecord> GetLongs() => scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<LongRecord>>();
        var ints = GetInts();
        var longs = GetLongs();
        Assert.AreSame(ints, GetInts());
        Assert.AreSame(longs, GetLongs());
        var generalInts = scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<IntRecord>>();
        var generalLongs = scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<LongRecord>>();
        var work = scope.ServiceProvider.GetRequiredService<ISimpleUnitOfWork>();
        var intRecord = new IntRecord { Name = "int" };
        var longRecord = new LongRecord { Name = "long" };
        ints.Add(intRecord);
        longs.Add(longRecord);
        Assert.AreEqual(0, await ints.CountAsync());
        Assert.AreEqual(0, await longs.CountAsync());
        await work.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.AreEqual("int", (await ints.FindAsync(x => x.Id == intRecord.Id))!.Name);
        Assert.AreEqual("long", (await longs.FindAsync(x => x.Id == longRecord.Id))!.Name);
        Assert.AreEqual(0, db.ChangeTracker.Entries().Count());

        var trackedInt = await generalInts.FindAsync(x => x.Id == intRecord.Id, tracking: true);
        var trackedLong = await generalLongs.FindAsync(x => x.Id == longRecord.Id, tracking: true);
        ints.Update(new IntRecord { Id = intRecord.Id, Name = "updated int" });
        longs.Update(new LongRecord { Id = longRecord.Id, Name = "updated long" });
        Assert.AreEqual("updated int", trackedInt!.Name);
        Assert.AreEqual("updated long", trackedLong!.Name);
        Assert.AreEqual(2, db.ChangeTracker.Entries().Count());
        await work.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.AreEqual("updated int", (await generalInts.FindAsync(x => x.Id == intRecord.Id))!.Name);
        Assert.AreEqual("updated long", (await generalLongs.FindAsync(x => x.Id == longRecord.Id))!.Name);

        ints.Remove((await ints.FindAsync(x => x.Id == intRecord.Id, tracking: true))!);
        longs.Remove((await longs.FindAsync(x => x.Id == longRecord.Id, tracking: true))!);
        Assert.AreEqual(1, await generalInts.CountAsync());
        Assert.AreEqual(1, await generalLongs.CountAsync());
        await work.SaveChangesAsync();
        Assert.IsNull(await generalInts.FindAsync(x => x.Id == intRecord.Id));
        Assert.IsNull(await generalLongs.FindAsync(x => x.Id == longRecord.Id));
    }

    [TestMethod]
    public void RepositoryImplementationsDoNotAllowInheritance()
    {
        Assert.IsTrue(typeof(SimpleBasicRepository<>).IsSealed);
    }

    public sealed class IntRecord
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    public sealed class LongRecord
    {
        public long Id { get; set; }
        public string Name { get; set; } = "";
    }

    public sealed class ShortKeyContext(DbContextOptions<ShortKeyContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<IntRecord>();
            modelBuilder.Entity<LongRecord>();
        }
    }
}
