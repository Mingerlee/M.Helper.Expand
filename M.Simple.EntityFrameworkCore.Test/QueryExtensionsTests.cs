using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.EntityFrameworkCore.Test;

[TestClass]
public sealed class QueryExtensionsTests
{
    private SqliteConnection _connection = null!;
    private QueryContext _db = null!;

    [TestInitialize]
    public async Task Initialize()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        _db = new QueryContext(new DbContextOptionsBuilder<QueryContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();
        _db.AddRange(Enumerable.Range(1, 7).Select(i => new Row
        {
            Id = i * 10, Amount = i, Name = "item-" + i, CreatedAt = new DateTime(2026, 1, i), Hidden = i == 7
        }));
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [TestMethod]
    public async Task Between_TranslatesInclusiveOptionalNumericAndDateBounds()
    {
        var query = _db.Set<Row>();
        CollectionAssert.AreEqual(new[] { 20, 30, 40 }, await query.WhereBetween(x => x.Id, 20, 40)
            .OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync());
        Assert.AreEqual(3, await query.WhereBetween(x => x.Amount, 4m, null).CountAsync());
        Assert.AreEqual(2, await query.WhereBetween(x => x.Amount, null, 2m).CountAsync());
        Assert.AreEqual(6, await query.WhereBetween(x => x.Id, null, null).CountAsync());
        Assert.AreEqual(0, await query.WhereBetween(x => x.Id, 40, 20).CountAsync());
        Assert.AreEqual(3, await query.WhereBetween(x => x.CreatedAt,
            new DateTime(2026, 1, 2), new DateTime(2026, 1, 4)).CountAsync());
    }

    [TestMethod]
    public async Task Any_CombinesDifferentParametersClosuresAndNestedLambdasInSql()
    {
        var names = new[] { "item-4" };
        var query = _db.Set<Row>().Where(x => x.Id < 60).WhereAny(
            first => first.Id == 10,
            second => names.Any(name => name == second.Name),
            third => third.Id == 70);
        CollectionAssert.AreEqual(new[] { 10, 40 }, await query.OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync());
        Assert.AreEqual(6, await _db.Set<Row>().WhereAny().CountAsync());
        Assert.AreEqual(1, await _db.Set<Row>().WhereAny(x => x.Id == 20).CountAsync());
    }

    [TestMethod]
    public void Filters_RejectMissingArguments()
    {
        IQueryable<Row> missing = null!;
        Assert.ThrowsException<ArgumentNullException>(() => missing.WhereBetween(x => x.Id, 1, 2));
        Assert.ThrowsException<ArgumentNullException>(() => _db.Set<Row>().WhereBetween<Row, int>(null!, 1, 2));
        Assert.ThrowsException<ArgumentNullException>(() => missing.WhereAny(x => true));
        Assert.ThrowsException<ArgumentNullException>(() => _db.Set<Row>().WhereAny(null!));
        Assert.ThrowsException<ArgumentNullException>(() => _db.Set<Row>().WhereAny(x => true, null!));
    }

    [TestMethod]
    public async Task Batches_UseUniqueCursorRespectFiltersAndDoNotTrack()
    {
        var batches = new List<IReadOnlyList<Row>>();
        await foreach (var batch in _db.Set<Row>().Where(x => x.Id >= 20).OrderByDescending(x => x.Id)
            .ToBatchesAsync(x => x.Id, batchSize: 2))
            batches.Add(batch);
        CollectionAssert.AreEqual(new[] { 2, 2, 1 }, batches.Select(x => x.Count).ToArray());
        CollectionAssert.AreEqual(new[] { 20, 30, 40, 50, 60 }, batches.SelectMany(x => x).Select(x => x.Id).ToArray());
        Assert.AreEqual(0, _db.ChangeTracker.Entries().Count());
        var count = 0;
        await foreach (var batch in _db.Set<Row>().Where(x => false).ToBatchesAsync(x => x.Id, 2)) count++;
        Assert.AreEqual(0, count);
    }

    [TestMethod]
    public async Task Batches_CanDeleteProcessedRowsAndCaptureCursorBeforeYield()
    {
        var ids = new List<int>();
        await foreach (var batch in _db.Set<Row>().ToBatchesAsync(x => x.Id, 2))
        {
            var currentIds = batch.Select(x => x.Id).ToArray();
            ids.AddRange(currentIds);
            await _db.Set<Row>().Where(x => currentIds.Contains(x.Id)).ExecuteDeleteAsync();
            batch[^1].Id = int.MaxValue;
        }
        CollectionAssert.AreEqual(new[] { 10, 20, 30, 40, 50, 60 }, ids);
        Assert.AreEqual(1, await _db.Set<Row>().IgnoreQueryFilters().CountAsync());
    }

    [TestMethod]
    public async Task Batches_ValidateInputsAndSupportCancellationBetweenBatches()
    {
        async Task Read(IAsyncEnumerable<IReadOnlyList<Row>> batches)
        {
            await foreach (var batch in batches) { }
        }
        await Assert.ThrowsExceptionAsync<ArgumentNullException>(() => Read(((IQueryable<Row>)null!).ToBatchesAsync(x => x.Id)));
        await Assert.ThrowsExceptionAsync<ArgumentNullException>(() => Read(_db.Set<Row>().ToBatchesAsync<Row, int>(null!)));
        await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => Read(_db.Set<Row>().ToBatchesAsync(x => x.Id, 0)));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => Read(_db.Set<Row>().ToBatchesAsync(x => x.Id + 1)));
        await Assert.ThrowsExceptionAsync<NotSupportedException>(() => Read(_db.Set<Row>().ToBatchesAsync(x => x.Token)));
        using var cancellation = new CancellationTokenSource();
        await using var iterator = _db.Set<Row>().ToBatchesAsync(x => x.Id, 2)
            .GetAsyncEnumerator(cancellation.Token);
        Assert.IsTrue(await iterator.MoveNextAsync());
        cancellation.Cancel();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () => { await iterator.MoveNextAsync(); });
    }

    public sealed class Row
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public decimal Amount { get; set; }
        public DateTime CreatedAt { get; set; }
        public Guid Token { get; set; }
        public bool Hidden { get; set; }
    }

    private sealed class QueryContext(DbContextOptions<QueryContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Row>().HasQueryFilter(x => !x.Hidden);
    }
}
