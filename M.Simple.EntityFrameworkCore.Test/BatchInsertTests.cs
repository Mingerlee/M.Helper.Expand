using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.EntityFrameworkCore.Test;

[TestClass]
public sealed class BatchInsertTests
{
    [TestMethod]
    public async Task UnsupportedProviderIsRejectedBeforeEnumeratingInputOrOpeningConnection()
    {
        using var db = new TestContext(new DbContextOptionsBuilder<TestContext>().UseSqlite("Data Source=:memory:").Options);
        IEnumerable<Product> NeverEnumerate()
        {
            throw new AssertFailedException("Unsupported provider must not consume input.");
#pragma warning disable CS0162
            yield break;
#pragma warning restore CS0162
        }
        await Assert.ThrowsExceptionAsync<NotSupportedException>(() => db.InsertInBatchesAsync(NeverEnumerate()));
        Assert.AreEqual(System.Data.ConnectionState.Closed, db.Database.GetDbConnection().State);
    }

    [TestMethod]
    public async Task InvalidArgumentsAndCancellationFailBeforeDatabaseAccess()
    {
        using var db = new TestContext(new DbContextOptionsBuilder<TestContext>().UseSqlite("Data Source=:memory:").Options);
        await Assert.ThrowsExceptionAsync<ArgumentNullException>(() => ((DbContext)null!).InsertInBatchesAsync(Array.Empty<Product>()));
        await Assert.ThrowsExceptionAsync<ArgumentNullException>(() => db.InsertInBatchesAsync<Product>(null!));
        await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => db.InsertInBatchesAsync(Array.Empty<Product>(), new() { BatchSize = 0 }));
        await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => db.InsertInBatchesAsync(Array.Empty<Product>(), new() { MaxRowsPerStatement = 0 }));
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => db.InsertInBatchesAsync(Array.Empty<Product>(), cancellationToken: cts.Token));
    }
}
