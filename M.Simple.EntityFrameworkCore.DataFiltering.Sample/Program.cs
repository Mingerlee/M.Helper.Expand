using M.Simple.EntityFrameworkCore.DataFiltering;

var context = new DataFilterContext("alice", "orders", "read", "company-a");
var mappingJson = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "mapping.json"));
var ruleJson = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "rule.json"));
var mapping = DataFilterMapping<Order>.FromJson(mappingJson,
    new HashSet<string>(["DepartmentIds", "ProductIds", "Amount"], StringComparer.Ordinal))
    .Require(x => x.TenantId == context.TenantId);

var source = new NamedDataFilterValueSource(new Dictionary<string, Func<DataFilterContext, CancellationToken, Task<IReadOnlyCollection<object?>>>>
{
    ["roleDepartments"] = (subject, _) => Task.FromResult<IReadOnlyCollection<object?>>(
        subject.SubjectId == "alice" && subject.TenantId == "company-a" ? ["D1"] : []),
    ["temporaryDepartments"] = (subject, _) => Task.FromResult<IReadOnlyCollection<object?>>(
        subject.SubjectId == "alice" && subject.TenantId == "company-a" ? ["D2"] : []),
    ["products"] = (subject, _) => Task.FromResult<IReadOnlyCollection<object?>>(
        subject.SubjectId == "alice" && subject.TenantId == "company-a" ? [7] : [])
});
var provider = new NamedSourceDataFilterScopeProvider(source, ruleJson);
var orders = new[]
{
    new Order(1, "company-a", ["D1"], [7], 100),
    new Order(2, "company-a", ["D2", "D3"], [7, 8], 200),
    new Order(3, "company-a", ["D1"], [8], 300),
    new Order(4, "company-b", ["D1"], [7], 400),
    new Order(5, "company-a", ["D1"], [7], 2000)
}.AsQueryable();

var filtered = await orders.WhereDataScopeAsync(provider, context, mapping);
var ids = filtered.OrderBy(x => x.Id).Select(x => x.Id).ToArray();
if (!ids.SequenceEqual([1, 2])) throw new InvalidOperationException("Dynamic permissions produced unexpected results.");
Console.WriteLine($"Dynamic mapping + role/temporary/product sources: {string.Join(", ", ids)}");

var scope = DataFilterScope.Restricted(DataFilter.CoveredBy("departments", new[] { "D1", "D2" }));
var strict = orders.WhereDataScope(scope, mapping).OrderBy(x => x.Id).Select(x => x.Id).ToArray();
if (!strict.SequenceEqual([1, 3, 5])) throw new InvalidOperationException($"CoveredBy produced unexpected results: {string.Join(",", strict)}");
Console.WriteLine($"CoveredBy + required tenant: {string.Join(", ", strict)}");

record Order(int Id, string TenantId, List<string> DepartmentIds, List<int> ProductIds, int Amount);
