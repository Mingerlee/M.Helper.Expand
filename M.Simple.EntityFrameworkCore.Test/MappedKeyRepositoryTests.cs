using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.EntityFrameworkCore.Test;

[TestClass]
public class MappedKeyRepositoryTests
{
    [TestMethod]
    public async Task AttributeKeySupportsQueriesTrackedUpdatesAndDeletes()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new KeyContext(new DbContextOptionsBuilder<KeyContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var repository = new SimpleBasicRepository<Apply>(new Accessor(db));
        var first = new Apply { Name = "first" };
        var second = new Apply { Name = "second" };
        repository.AddRange([first, second]);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Assert.AreEqual("first", (await repository.FindAsync(x => x.ApplyId == first.ApplyId))!.Name);
        Assert.AreEqual(0, db.ChangeTracker.Entries().Count());
        var tracked = await repository.FindAsync(x => x.ApplyId == first.ApplyId, tracking: true);
        repository.Update(new Apply { ApplyId = first.ApplyId, Name = "updated" });
        Assert.AreEqual("updated", tracked!.Name);
        repository.UpdateProperties(new Apply { ApplyId = first.ApplyId, Name = "partial" }, x => x.Name);
        Assert.AreEqual("partial", tracked.Name);
        await db.SaveChangesAsync();
        repository.RemoveRange([new Apply { ApplyId = first.ApplyId }, new Apply { ApplyId = second.ApplyId }]);
        await db.SaveChangesAsync();
        Assert.AreEqual(0, await repository.CountAsync());

        var pendingA = new Apply { Name = "keep" };
        var pendingB = new Apply { Name = "remove" };
        repository.AddRange([pendingA, pendingB]);
        repository.Remove(pendingB);
        await db.SaveChangesAsync();
        Assert.AreEqual("keep", (await repository.FindListAsync()).Single().Name);
        repository.Remove((await repository.FindAsync(x => x.ApplyId == pendingA.ApplyId, tracking: true))!);
        await db.SaveChangesAsync();
        Assert.IsNull(await repository.FindAsync(x => x.ApplyId == pendingA.ApplyId));
    }

    [TestMethod]
    public async Task FluentKeySupportsStringKeysAndQueryFilters()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new KeyContext(new DbContextOptionsBuilder<KeyContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var repository = new SimpleBasicRepository<CodeRecord>(new Accessor(db));
        repository.AddRange([new() { Code = "visible" }, new() { Code = "hidden" }]);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.IsNotNull(await repository.FindAsync(x => x.Code == "visible"));
        Assert.IsNull(await repository.FindAsync(x => x.Code == "hidden"));
        Assert.IsNull(await repository.FindAsync(x => x.Code == "hidden"));
        Assert.AreEqual(0, db.ChangeTracker.Entries().Count());
        repository.Update(new CodeRecord { Code = "visible", Name = "changed" });
        await db.SaveChangesAsync();
        Assert.AreEqual("changed", (await repository.FindAsync(x => x.Code == "visible"))!.Name);
    }

    [TestMethod]
    public void InvalidMappingsFailWhenRepositoryIsCreated()
    {
        using var db = new KeyContext(new DbContextOptionsBuilder<KeyContext>().UseSqlite("Data Source=:memory:").Options);
        var accessor = new Accessor(db);
        Assert.IsNotNull(new SimpleBasicRepository<Apply>(accessor));
        Assert.IsNotNull(new SimpleBasicRepository<Composite>(accessor));
        Assert.ThrowsException<InvalidOperationException>(() => new SimpleBasicRepository<Keyless>(accessor));
        Assert.ThrowsException<InvalidOperationException>(() => new SimpleBasicRepository<Unmapped>(accessor));
    }

    public sealed class Apply
    {
        [Key, Column("id"), DisplayName("自增id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int ApplyId { get; set; }
        public string Name { get; set; } = "";
    }

    public sealed class CodeRecord
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
    }

    public sealed class Composite { public int A { get; set; } public int B { get; set; } }
    public sealed class Keyless { public string Name { get; set; } = ""; }
    public sealed class Unmapped { public int Id { get; set; } }
    private sealed class Accessor(DbContext context) : ISimpleDbContext { public DbContext Context => context; }

    public sealed class KeyContext(DbContextOptions<KeyContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Apply>();
            modelBuilder.Entity<CodeRecord>().HasKey(x => x.Code);
            modelBuilder.Entity<CodeRecord>().HasQueryFilter(x => x.Code != "hidden");
            modelBuilder.Entity<Composite>().HasKey(x => new { x.A, x.B });
            modelBuilder.Entity<Keyless>().HasNoKey();
        }
    }
}
