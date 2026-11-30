using M.Simple.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

await using var connection = new SqliteConnection("Data Source=:memory:");
await connection.OpenAsync();
var services = new ServiceCollection();
services.AddDbContext<SampleContext>(options => options.UseSqlite(connection));
services.AddSimpleEfCore<SampleContext>();
await using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
var db = scope.ServiceProvider.GetRequiredService<SampleContext>();
await db.Database.EnsureCreatedAsync();
var products = scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<Product, long>>();
var work = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

await work.BeginTransactionAsync();
var product = new Product { Name = "Sample", Price = 10 };
products.Add(product);
await work.SaveChangesAsync();
Console.WriteLine($"Created: {(await products.GetByKeyAsync(product.Id))!.Name}");
products.UpdateProperties(new Product { Id = product.Id, Price = 20 }, p => p.Price);
await work.SaveChangesAsync();
var page = await products.Query().OrderBy(p => p.Id)
    .Select(p => new { p.Id, p.Name, p.Price }).ToPageAsync();
Console.WriteLine($"Page: {page.Items.Count} / {page.TotalCount}");
await products.ExecuteUpdateAsync(p => p.Id == product.Id, setters => setters.SetProperty(p => p.Price, 30m));
await products.ExecuteDeleteAsync(p => p.Id == product.Id);
await work.RollbackTransactionAsync();
Console.WriteLine($"Rows after rollback: {await products.CountAsync()}");

public sealed class Product : Entity<long>
{
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
}

public sealed class SampleContext(DbContextOptions<SampleContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<Product>();
}
