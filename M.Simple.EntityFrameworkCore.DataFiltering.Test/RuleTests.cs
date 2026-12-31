using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.EntityFrameworkCore.DataFiltering.Test;

[TestClass]
public sealed class RuleTests
{
    private static readonly Item[] Rows =
    [
        new() { Id = 1, Tenant = "t1", Amount = 10, Departments = ["D1"], Details = new() { Code = "A" } },
        new() { Id = 2, Tenant = "t1", Amount = 20, Departments = ["D2", "D3"] },
        new() { Id = 3, Tenant = "t2", Amount = 30, Departments = ["D1", "D2"] },
        new() { Id = 4, Tenant = "t1", Amount = null, Departments = [] },
        new() { Id = 5, Tenant = "t1", Departments = null }
    ];

    [DataTestMethod]
    [DataRow(DataFilterOperator.Overlaps, "1,2,3")]
    [DataRow(DataFilterOperator.CoveredBy, "1,3")]
    [DataRow(DataFilterOperator.ContainsAll, "3")]
    public void CollectionOperators_HaveDistinctSemantics(DataFilterOperator op, string expected)
    {
        var mapping = DataFilterMap.For<Item>().Collection("departments", x => x.Departments);
        var scope = DataFilterScope.Restricted(new DataFilterCondition("departments", op, new object?[] { "D1", "D2" }));
        Assert.AreEqual(expected, string.Join(",", Rows.AsQueryable().WhereDataScope(scope, mapping).Select(x => x.Id)));
        Assert.AreEqual(0, Rows.AsQueryable().WhereDataScope(DataFilterScope.Restricted(
            new DataFilterCondition("departments", op, [])), mapping).Count());
    }

    [TestMethod]
    public void ObjectAndNestedCollectionSelectors_AreNullSafe()
    {
        var rows = new[]
        {
            new Item { Id = 1, Objects = [new() { Code = "A" }] },
            new Item { Id = 2, Objects = [null!, new() { Code = "B" }] },
            new Item { Id = 3, Objects = null }
        }.AsQueryable();
        var typed = DataFilterMap.For<Item>().Collection("objects", x => x.Objects, x => x.Code);
        var dynamic = DataFilterMap.For<Item>().Collection("objects", "Objects", "Code");
        var scope = DataFilterScope.Restricted(DataFilter.Overlaps("objects", new[] { "B" }));
        CollectionAssert.AreEqual(new[] { 2 }, rows.WhereDataScope(scope, typed).Select(x => x.Id).ToArray());
        CollectionAssert.AreEqual(new[] { 2 }, rows.WhereDataScope(scope, dynamic).Select(x => x.Id).ToArray());
    }

    [TestMethod]
    public void ScalarOperators_AndNestedPaths_SupportNullableValues()
    {
        var mapping = DataFilterMap.For<Item>().Field("amount", x => x.Amount).Field("code", "Details.Code");
        var query = Rows.AsQueryable();
        CollectionAssert.AreEqual(new[] { 1, 2 }, query.WhereDataScope(DataFilterScope.Restricted(DataFilter.Between<int?>("amount", 10, 20)), mapping).Select(x => x.Id).ToArray());
        CollectionAssert.AreEqual(new[] { 2 }, query.WhereDataScope(DataFilterScope.Restricted(DataFilter.In<int>("amount", new int?[] { 20 })), mapping).Select(x => x.Id).ToArray());
        CollectionAssert.AreEqual(new[] { 4, 5 }, query.WhereDataScope(DataFilterScope.Restricted(DataFilter.IsNull("amount")), mapping).Select(x => x.Id).ToArray());
        CollectionAssert.AreEqual(new[] { 1 }, query.WhereDataScope(DataFilterScope.Restricted(DataFilter.Equal("code", "A")), mapping).Select(x => x.Id).ToArray());
        Assert.AreEqual(0, query.WhereDataScope(DataFilterScope.Restricted(DataFilter.IsNull("code")), mapping).Count());
        Assert.AreEqual(1, query.WhereDataScope(DataFilterScope.Restricted(DataFilter.GreaterThan<int?>("amount", 20)), mapping).Count());
        Assert.AreEqual(2, query.WhereDataScope(DataFilterScope.Restricted(DataFilter.GreaterThanOrEqual<int?>("amount", 20)), mapping).Count());
        Assert.AreEqual(1, query.WhereDataScope(DataFilterScope.Restricted(DataFilter.LessThan<int?>("amount", 20)), mapping).Count());
        Assert.AreEqual(2, query.WhereDataScope(DataFilterScope.Restricted(DataFilter.LessThanOrEqual<int?>("amount", 20)), mapping).Count());
    }

    [TestMethod]
    public void RequiredPredicate_IsAppliedEvenToAll()
    {
        var map = DataFilterMap.For<Item>().Require(x => x.Tenant == "t1");
        Assert.AreEqual(4, Rows.AsQueryable().WhereDataScope(DataFilterScope.All, map).Count());
        Assert.AreEqual(0, Rows.AsQueryable().WhereDataScope(DataFilterScope.None, map).Count());
    }

    [TestMethod]
    public async Task JsonRule_ResolvesMultipleSourcesAndDoesNotShareUserValues()
    {
        var calls = 0;
        var sources = new NamedDataFilterValueSource(new Dictionary<string, Func<DataFilterContext, CancellationToken, Task<IReadOnlyCollection<object?>>>>
        {
            ["role"] = (context, _) => { calls++; return Task.FromResult<IReadOnlyCollection<object?>>([context.SubjectId == "alice" ? "D1" : "D3"]); },
            ["temporary"] = (_, _) => Task.FromResult<IReadOnlyCollection<object?>>(["D2"])
        });
        var provider = new NamedSourceDataFilterScopeProvider(sources, """
        {"operator":"and","children":[
          {"operator":"or","children":[
            {"operator":"overlaps","field":"departments","source":"role"},
            {"operator":"overlaps","field":"departments","source":"temporary"}]},
          {"operator":"overlaps","field":"departments","source":"role"},
          {"operator":"between","field":"amount","values":[10,30]}]}
        """);
        var map = DataFilterMap.For<Item>().Collection("departments", "Departments").Field("amount", "Amount");
        var alice = await Rows.AsQueryable().WhereDataScopeAsync(provider, new("alice", "orders", "read"), map);
        var bob = await Rows.AsQueryable().WhereDataScopeAsync(provider, new("bob", "orders", "read"), map);
        CollectionAssert.AreEqual(new[] { 1, 3 }, alice.Select(x => x.Id).ToArray());
        CollectionAssert.AreEqual(new[] { 2 }, bob.Select(x => x.Id).ToArray());
        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public async Task InvalidConfigurationAndMissingSources_Throw()
    {
        var map = DataFilterMap.For<Item>().Collection("departments", "Departments").Field("amount", "Amount");
        var query = Rows.AsQueryable();
        Assert.ThrowsException<InvalidOperationException>(() => query.WhereDataScope(DataFilterScope.Restricted(DataFilter.Overlaps("departments", new[] { 123 })), map));
        Assert.ThrowsException<InvalidOperationException>(() => query.WhereDataScope(new(DataFilterScopeMode.Restricted), map));
        Assert.ThrowsException<ArgumentException>(() => DataFilter.And());
        Assert.ThrowsException<InvalidOperationException>(() => query.WhereDataScope(DataFilterScope.Restricted(new DataFilterGroup(DataFilterGroupOperator.Or, [])), map));
        Assert.ThrowsException<ArgumentException>(() => DataFilterMap.For<Item>().Collection("bad", "Tenant"));
        Assert.ThrowsException<InvalidOperationException>(() => DataFilterMapping<Item>.FromJson(
            """[{"name":"departments","path":"Departments","kind":"collection"}]""", new HashSet<string>()));
        Assert.ThrowsException<InvalidOperationException>(() => DataFilterMapping<Item>.FromJson(
            """[{"name":"departments","path":"Departments","kind":"collection","typo":true}]"""));
        var sources = new NamedDataFilterValueSource(new Dictionary<string, Func<DataFilterContext, CancellationToken, Task<IReadOnlyCollection<object?>>>>());
        var missing = new NamedSourceDataFilterScopeProvider(sources, """{"operator":"overlaps","field":"departments","source":"missing"}""");
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => missing.GetScopeAsync(new("alice", "orders", "read")));
        var empty = new NamedSourceDataFilterScopeProvider(sources, """{"operator":"and","children":[]}""");
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => empty.GetScopeAsync(new("alice", "orders", "read")));
    }

    [TestMethod]
    public void UnknownOperator_DoesNotBecomeAnEmptyResult()
    {
        var map = DataFilterMap.For<Item>().Collection("departments", "Departments");
        var condition = new DataFilterCondition("departments", (DataFilterOperator)123, []);
        Assert.ThrowsException<InvalidOperationException>(() => Rows.AsQueryable().WhereDataScope(DataFilterScope.Restricted(condition), map));
    }

    private sealed class Item
    {
        public int Id { get; init; }
        public string Tenant { get; init; } = "";
        public int? Amount { get; init; }
        public List<string>? Departments { get; init; }
        public List<Details>? Objects { get; init; }
        public Details? Details { get; init; }
    }

    private sealed class Details
    {
        public string? Code { get; init; }
    }
}
