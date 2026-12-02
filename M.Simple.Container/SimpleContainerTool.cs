using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace M.Simple.Container;

/// <summary>Optional process-wide compatibility entry point for manual service resolution.</summary>
public static class SimpleContainerTool
{
    private sealed record ContainerBinding(IServiceProvider Root, Func<IServiceProvider?>? CurrentScope);

    private static ContainerBinding? _binding;

    /// <summary>Binds a hosted application's root provider and unbinds it when the application stops.</summary>
    public static void SetContainer(IServiceProvider serviceProvider)
        => SetContainer(serviceProvider, null);

    /// <summary>Binds the root provider and a callback returning the current request's service provider.</summary>
    public static void SetContainer(IServiceProvider serviceProvider, Func<IServiceProvider?>? currentScopeProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        var lifetime = serviceProvider.GetRequiredService<IHostApplicationLifetime>();
        Initialize(serviceProvider, currentScopeProvider);
        lifetime.ApplicationStopped.Register(() => Reset(serviceProvider));
    }

    /// <summary>Binds the application's root provider. Only one application can be bound at a time.</summary>
    public static void Initialize(IServiceProvider serviceProvider)
        => Initialize(serviceProvider, null);

    /// <summary>Binds a root provider and an optional current-scope callback without taking ownership of either.</summary>
    public static void Initialize(IServiceProvider serviceProvider, Func<IServiceProvider?>? currentScopeProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        var binding = new ContainerBinding(serviceProvider, currentScopeProvider);
        var existing = Interlocked.CompareExchange(ref _binding, binding, null);
        if (existing is not null && !ReferenceEquals(existing.Root, serviceProvider))
            throw new InvalidOperationException("SimpleContainerTool is already initialized with another service provider.");
        if (existing is not null && currentScopeProvider is not null
            && !Equals(existing.CurrentScope, currentScopeProvider))
            throw new InvalidOperationException("SimpleContainerTool is already initialized with a different current-scope callback. Reset the container before changing it.");
    }

    /// <summary>Unbinds the matching provider without disposing the application-owned container.</summary>
    public static void Reset(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        var binding = Volatile.Read(ref _binding);
        if (binding is not null && ReferenceEquals(binding.Root, serviceProvider))
            Interlocked.CompareExchange(ref _binding, null, binding);
    }

    /// <summary>Resolves a service from the current request scope. Does not create or dispose a scope.</summary>
    /// <remarks>Requires a current-scope callback at binding time. Throws outside a request; never falls back to the root provider.</remarks>
    public static T Resolve<T>() where T : notnull
    {
        var binding = GetBinding();
        var currentScope = binding.CurrentScope
            ?? throw new InvalidOperationException("Configure a current-scope callback with SimpleContainerTool.SetContainer or Initialize before calling Resolve.");
        var provider = currentScope()
            ?? throw new InvalidOperationException("No current request scope is available. For background work, use BeginLifetimeScope and resolve services inside that scope.");
        if (ReferenceEquals(provider, binding.Root))
            throw new InvalidOperationException("The current-scope callback must return a scoped provider, not the root container.");
        return provider.GetRequiredService<T>();
    }

    /// <summary>Creates an independent scope. Resolve and use scoped services before disposing it.</summary>
    public static SimpleLifetimeScope BeginLifetimeScope()
    {
        return new SimpleLifetimeScope(GetBinding().Root.CreateScope());
    }

    private static ContainerBinding GetBinding() => Volatile.Read(ref _binding)
        ?? throw new InvalidOperationException("Call SimpleContainerTool.SetContainer(app.Services) before resolving services. For standalone containers, use Initialize(serviceProvider).");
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
