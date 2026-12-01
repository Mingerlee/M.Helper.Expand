using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.Container.Test;

[TestClass]
[DoNotParallelize]
public class SimpleContainerToolTests
{
    [TestMethod]
    public void SetContainerUnbindsWhenApplicationStops()
    {
        using var lifetime = new TestLifetime();
        var services = new ServiceCollection();
        services.AddSingleton<IHostApplicationLifetime>(lifetime);
        services.AddScoped<Tracked>();
        using var root = services.BuildSimpleServiceProvider();
        SimpleContainerTool.SetContainer(root);
        try
        {
            using (var scope = SimpleContainerTool.BeginLifetimeScope())
                Assert.IsNotNull(scope.Resolve<Tracked>());
            lifetime.Stopped.Cancel();
            Assert.ThrowsException<InvalidOperationException>(() => SimpleContainerTool.BeginLifetimeScope());
            using var direct = root.CreateScope();
            Assert.IsNotNull(direct.ServiceProvider.GetRequiredService<Tracked>());
        }
        finally { SimpleContainerTool.Reset(root); }
    }

    private sealed class TestLifetime : IHostApplicationLifetime, IDisposable
    {
        public CancellationTokenSource Stopped { get; } = new();
        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => CancellationToken.None;
        public CancellationToken ApplicationStopped => Stopped.Token;
        public void StopApplication() => Stopped.Cancel();
        public void Dispose() => Stopped.Dispose();
    }

    [TestMethod]
    public void BindingScopesAndDisposal()
    {
        Assert.ThrowsException<InvalidOperationException>(() => SimpleContainerTool.BeginLifetimeScope());
        var services = new ServiceCollection();
        services.AddScoped<Tracked>();
        using var root = services.BuildSimpleServiceProvider();
        using var other = services.BuildSimpleServiceProvider();
        SimpleContainerTool.Initialize(root);
        try
        {
            SimpleContainerTool.Initialize(root);
            Assert.ThrowsException<InvalidOperationException>(() => SimpleContainerTool.Initialize(other));
            SimpleContainerTool.Reset(other);
            using var first = SimpleContainerTool.BeginLifetimeScope();
            var instance = first.Resolve<Tracked>();
            Assert.AreSame(instance, first.Resolve<Tracked>());
            using (var second = SimpleContainerTool.BeginLifetimeScope())
                Assert.AreNotSame(instance, second.Resolve<Tracked>());
            first.Dispose();
            Assert.IsTrue(instance.Disposed);
            Assert.ThrowsException<ObjectDisposedException>(() => first.Resolve<Tracked>());
        }
        finally { SimpleContainerTool.Reset(root); }
        Assert.ThrowsException<InvalidOperationException>(() => SimpleContainerTool.BeginLifetimeScope());
        using var scope = root.CreateScope();
        Assert.IsNotNull(scope.ServiceProvider.GetRequiredService<Tracked>());
    }

    [TestMethod]
    public async Task AsyncScopeDisposesAsyncOnlyServices()
    {
        var services = new ServiceCollection();
        services.AddScoped<AsyncTracked>();
        using var root = services.BuildSimpleServiceProvider();
        SimpleContainerTool.Initialize(root);
        try
        {
            AsyncTracked instance;
            await using (var scope = SimpleContainerTool.BeginLifetimeScope())
                instance = scope.Resolve<AsyncTracked>();
            Assert.IsTrue(instance.Disposed);
        }
        finally { SimpleContainerTool.Reset(root); }
    }

    public sealed class Tracked : IDisposable
    {
        public bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
    }

    public sealed class AsyncTracked : IAsyncDisposable
    {
        public bool Disposed { get; private set; }
        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
