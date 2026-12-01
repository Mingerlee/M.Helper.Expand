using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace M.Simple.Container;

/// <summary>Optional process-wide compatibility entry point for manual service resolution.</summary>
public static class SimpleContainerTool
{
    private static IServiceProvider? _serviceProvider;

    /// <summary>Binds a hosted application's root provider and unbinds it when the application stops.</summary>
    public static void SetContainer(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        var lifetime = serviceProvider.GetRequiredService<IHostApplicationLifetime>();
        Initialize(serviceProvider);
        lifetime.ApplicationStopped.Register(() => Reset(serviceProvider));
    }

    /// <summary>Binds the application's root provider. Only one application can be bound at a time.</summary>
    public static void Initialize(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        var existing = Interlocked.CompareExchange(ref _serviceProvider, serviceProvider, null);
        if (existing is not null && !ReferenceEquals(existing, serviceProvider))
            throw new InvalidOperationException("SimpleContainerTool is already initialized with another service provider.");
    }

    /// <summary>Unbinds the matching provider without disposing the application-owned container.</summary>
    public static void Reset(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        Interlocked.CompareExchange(ref _serviceProvider, null, serviceProvider);
    }

    /// <summary>Creates an independent scope. Resolve and use scoped services before disposing it.</summary>
    public static SimpleLifetimeScope BeginLifetimeScope()
    {
        var provider = Volatile.Read(ref _serviceProvider)
            ?? throw new InvalidOperationException("Call SimpleContainerTool.SetContainer(app.Services) before resolving services. For standalone containers, use Initialize(serviceProvider).");
        return new SimpleLifetimeScope(provider.CreateScope());
    }
}

/// <summary>A DI scope with Autofac-style resolution syntax.</summary>
public sealed class SimpleLifetimeScope : IDisposable, IAsyncDisposable
{
    private readonly IServiceScope _scope;

    internal SimpleLifetimeScope(IServiceScope scope) => _scope = scope;

    public T Resolve<T>() where T : notnull => _scope.ServiceProvider.GetRequiredService<T>();

    public void Dispose() => _scope.Dispose();

    public ValueTask DisposeAsync()
        => _scope is IAsyncDisposable disposable ? disposable.DisposeAsync() : DisposeSynchronously();

    private ValueTask DisposeSynchronously()
    {
        _scope.Dispose();
        return ValueTask.CompletedTask;
    }
}
