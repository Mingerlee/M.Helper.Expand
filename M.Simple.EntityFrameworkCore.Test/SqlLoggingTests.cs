using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.EntityFrameworkCore.Test;

[TestClass]
public sealed class SqlLoggingTests
{
    [TestMethod]
    public async Task CombinedRegistrationLogsSyncAsyncAndErrorsWithoutParameterValues()
    {
        var sink = new Sink();
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(sink));
        services.AddSimpleEfCore<TestContext>(o => o.UseSqlite("Data Source=:memory:"),
            o => o.SlowCommandThreshold = TimeSpan.Zero);
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestContext>();
        Assert.IsNotNull(scope.ServiceProvider.GetRequiredService<ISimpleBasicRepository<Product>>());
        Assert.AreSame(scope.ServiceProvider.GetRequiredService<ISimpleUnitOfWork>(), scope.ServiceProvider.GetRequiredService<ISimpleUnitOfWork>());
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        sink.Entries.Clear();
        var secret = "private-parameter-value";
        await db.Set<Product>().Where(p => p.Name == secret).ToListAsync();
        db.Set<Product>().Where(p => p.Name == secret).ToList();
        await db.Database.ExecuteSqlRawAsync("UPDATE ef_test_products SET Name = 'updated'");
        await Assert.ThrowsExceptionAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync("SELECT * FROM missing_table"));
        Assert.AreEqual(4, sink.Entries.Count);
        Assert.IsTrue(sink.Entries.Any(x => x.Level == LogLevel.Error && x.Message.Contains("Failed")));
        Assert.IsTrue(sink.Entries.Any(x => x.Level == LogLevel.Warning && x.Message.Contains("Succeeded")));
        Assert.IsFalse(sink.Entries.Any(x => x.Message.Contains(secret)));
        Assert.IsTrue(sink.Entries.Any(x => x.Message.Contains("@__secret")));
    }

    [TestMethod]
    public async Task LoggingIsOptionalAndDirectCommandsBypassInterceptor()
    {
        var sink = new Sink();
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(sink));
        services.AddSimpleEfCore<TestContext>(o => o.UseSqlite("Data Source=:memory:"));
        await using var provider = services.BuildServiceProvider();
        Assert.IsNull(provider.GetService<SimpleSqlLoggingInterceptor>());
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestContext>();
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT 1");
        Assert.AreEqual(0, sink.Entries.Count);

        var interceptor = new SimpleSqlLoggingInterceptor(sink.CreateTypedLogger(), Options.Create(new SimpleSqlLoggingOptions()));
        await using var logged = new TestContext(new DbContextOptionsBuilder<TestContext>()
            .UseSqlite("Data Source=:memory:").AddInterceptors(interceptor).Options);
        await logged.Database.OpenConnectionAsync();
        await using var command = logged.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT 1";
        await command.ExecuteScalarAsync(); // Same direct DbCommand path as InsertInBatchesAsync.
        Assert.AreEqual(0, sink.Entries.Count);
        await logged.Database.ExecuteSqlRawAsync("SELECT 1");
        Assert.AreEqual(1, sink.Entries.Count);
    }

    [TestMethod]
    public async Task RedactionAndTruncationWorkAndFormattingFailureDoesNotBreakQuery()
    {
        var sink = new Sink();
        var settings = new SimpleSqlLoggingOptions
        {
            LogParameterValues = true, ParameterValueFormatter = (_, _) => "REDACTED", MaxSqlLength = 20
        };
        await using var db = new TestContext(new DbContextOptionsBuilder<TestContext>().UseSqlite("Data Source=:memory:")
            .AddInterceptors(new SimpleSqlLoggingInterceptor(sink.CreateTypedLogger(), Options.Create(settings))).Options);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        sink.Entries.Clear();
        var secret = "secret-value";
        await db.Set<Product>().Where(p => p.Name == secret).ToListAsync();
        Assert.IsTrue(sink.Entries.Single().Message.Contains("REDACTED"));
        Assert.IsTrue(sink.Entries.Single().Message.Contains("[truncated]"));
        Assert.IsFalse(sink.Entries.Single().Message.Contains(secret));
        settings.ParameterValueFormatter = (_, _) => throw new InvalidOperationException("formatter failure");
        await db.Set<Product>().Where(p => p.Name == secret).ToListAsync();
    }

    [TestMethod]
    public void InvalidLoggingConfigurationAndDuplicateContextAreRejected()
    {
        var services = new ServiceCollection();
        services.AddSimpleEfCore<TestContext>(o => o.UseSqlite("Data Source=:memory:"), o => o.LogParameterValues = true);
        using var provider = services.BuildServiceProvider();
        Assert.ThrowsException<OptionsValidationException>(() => provider.GetRequiredService<SimpleSqlLoggingInterceptor>());
        Assert.ThrowsException<InvalidOperationException>(() => services.AddSimpleEfCore<TestContext>(o => o.UseSqlite("Data Source=:memory:")));
    }

    private sealed class Sink : ILoggerProvider
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];
        public ILogger CreateLogger(string categoryName) => new CapturingLogger(this, categoryName);
        public ILogger<SimpleSqlLoggingInterceptor> CreateTypedLogger()
            => new Logger<SimpleSqlLoggingInterceptor>(new LoggerFactory([this]));
        public void Dispose() { }
        private sealed class CapturingLogger(Sink sink, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (category == typeof(SimpleSqlLoggingInterceptor).FullName)
                    sink.Entries.Add((level, formatter(state, exception)));
            }
        }
    }
}
