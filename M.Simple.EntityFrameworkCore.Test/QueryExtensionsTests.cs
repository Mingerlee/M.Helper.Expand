using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text.Json;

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
    public async Task DynamicPage_ProjectsRequestedFieldsAndReturnsTotalCount()
    {
        var fields = CreateRowFields();
        var page = await _db.Set<Row>().OrderBy(x => x.Id)
            .ToDynamicPageAsync(new[] { "Id", "Name" }, fields, new DynamicPageQueryModel
            {
                Filter = new DynamicFilterGroup
                {
                    Logic = FilterLogic.And,
                    Conditions = [new(nameof(Row.Id), DynamicPageFilterOperator.GreaterThan, JsonSerializer.SerializeToElement(20))],
                    Groups = [new DynamicFilterGroup
                    {
                        Logic = FilterLogic.Or,
                        Conditions =
                        [
                            new(nameof(Row.Name), DynamicPageFilterOperator.Contains, JsonSerializer.SerializeToElement("item-5")),
                            new(nameof(Row.Name), DynamicPageFilterOperator.Equal, JsonSerializer.SerializeToElement("item-6"))
                        ]
                    }]
                }
            }, pageIndex: 1, pageSize: 2);

        Assert.AreEqual(2, page.TotalCount);
        Assert.AreEqual(2, page.Items.Count);
        var first = (IDictionary<string, object?>)page.Items[0];
        Assert.AreEqual(50, (int)first["Id"]!);
        Assert.AreEqual("item-5", (string)first["Name"]!);
        Assert.IsFalse(first.ContainsKey("Amount"));
    }

    [TestMethod]
    public async Task DynamicPage_UsesRegisteredFieldTypesAndOperatorWhitelist()
    {
        var fields = CreateRowFields();
        var page = await _db.Set<Row>().OrderBy(x => x.Id).ToDynamicPageAsync(["Id", "Amount"], fields,
            new DynamicPageQueryModel
            {
                Filter = new DynamicFilterGroup
                {
                    Conditions = [new(nameof(Row.Amount), DynamicPageFilterOperator.Between,
                        JsonSerializer.SerializeToElement(new[] { 3m, 5m }))]
                },
                Sorts = [new(nameof(Row.Id), Descending: true)]
            }, pageSize: 10);

        Assert.AreEqual(3, page.TotalCount);
        Assert.AreEqual(5m, (decimal)((IDictionary<string, object?>)page.Items[0])["Amount"]!);

        var invalid = new DynamicPageQueryModel
        {
            Filter = new DynamicFilterGroup
            {
                Conditions = [new(nameof(Row.Name), DynamicPageFilterOperator.GreaterThan, JsonSerializer.SerializeToElement("x"))]
            }
        };
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => _db.Set<Row>()
            .ToDynamicPageAsync(["Id"], fields, invalid));
    }

    [TestMethod]
    public async Task DynamicPage_QueryShapeMakesDerivedFieldsFilterableBeforePaging()
    {
        var source = _db.Set<Row>().OrderBy(x => x.Id);
        var shape = new DoubledAmountShape();
        var page = await source.ToDynamicPageAsync(["Id", "Balance"], shape,
            new DynamicPageQueryModel
            {
                Filter = new DynamicFilterGroup
                {
                    Conditions = [new("Balance", DynamicPageFilterOperator.GreaterThan, JsonSerializer.SerializeToElement(8m))]
                }
            }, pageSize: 10);

        Assert.AreEqual(2, page.TotalCount);
        Assert.AreEqual(10m, (decimal)((IDictionary<string, object?>)page.Items[0])["Balance"]!);
    }

    private static DynamicPageFields<Row> CreateRowFields()
        => new DynamicPageFields<Row>()
            .Add(nameof(Row.Id), x => x.Id, DynamicPageFilterOperator.Equal, DynamicPageFilterOperator.GreaterThan)
            .Add(nameof(Row.Name), x => x.Name, DynamicPageFilterOperator.Equal, DynamicPageFilterOperator.Contains)
            .Add(nameof(Row.Amount), x => x.Amount, DynamicPageFilterOperator.Equal, DynamicPageFilterOperator.Between);

    [TestMethod]
    public async Task DynamicPage_InAndNotInUseTypedCollections()
    {
        var fields = new DynamicPageFields<Row>()
            .Add("Id", x => x.Id, DynamicPageFilterOperator.In, DynamicPageFilterOperator.NotIn);
        foreach (var op in new[] { DynamicPageFilterOperator.In, DynamicPageFilterOperator.NotIn })
        {
            var page = await _db.Set<Row>().OrderBy(x => x.Id).ToDynamicPageAsync(["Id"], fields,
                new DynamicPageQueryModel
                {
                    Filter = new DynamicFilterGroup
                    {
                        Conditions = [new("Id", op, JsonSerializer.SerializeToElement(new[] { 20, 40 }))]
                    }
                });
            var ids = page.Items.Select(item => (int)((IDictionary<string, object?>)item)["Id"]!).ToArray();
            CollectionAssert.AreEqual(op == DynamicPageFilterOperator.In ? new[] { 20, 40 } : new[] { 10, 30, 50, 60 }, ids);
            Assert.AreEqual(ids.Length, page.TotalCount);
        }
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

    private sealed class DoubledAmountRow
    {
        public int Id { get; init; }
        public decimal Balance { get; init; }
    }

    private sealed class DoubledAmountShape : IDynamicPageQueryShape<Row, DoubledAmountRow>
    {
        public DynamicPageFields<DoubledAmountRow> Fields { get; } = new DynamicPageFields<DoubledAmountRow>()
            .Add(nameof(DoubledAmountRow.Id), x => x.Id, DynamicPageFilterOperator.Equal)
            .Add(nameof(DoubledAmountRow.Balance), x => x.Balance,
                DynamicPageFilterOperator.Equal, DynamicPageFilterOperator.GreaterThan);

        public IQueryable<DoubledAmountRow> BuildQuery(IQueryable<Row> source)
            => source.Select(x => new DoubledAmountRow { Id = x.Id, Balance = x.Amount * 2 });
    }

    private sealed class QueryContext(DbContextOptions<QueryContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Row>().HasQueryFilter(x => !x.Hidden);
    }
}
