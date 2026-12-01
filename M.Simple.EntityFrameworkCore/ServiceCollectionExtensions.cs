using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace M.Simple.EntityFrameworkCore;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the context, repository and unit of work. SQL logging is enabled only when a logging callback is supplied.</summary>
    public static IServiceCollection AddSimpleEfCore<TContext>(this IServiceCollection services,
        Action<DbContextOptionsBuilder> configureDbContext,
        Action<SimpleSqlLoggingOptions>? configureSqlLogging = null) where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configureDbContext);
        if (services.Any(x => x.ServiceType == typeof(ISimpleDbContext)))
            throw new InvalidOperationException("Only one default Simple EF Core context can be registered.");
        if (configureSqlLogging is not null) services.AddSimpleEfSqlLogging(configureSqlLogging);
        services.AddDbContext<TContext>((provider, options) =>
        {
            configureDbContext(options);
            if (configureSqlLogging is not null)
                options.AddInterceptors(provider.GetRequiredService<SimpleSqlLoggingInterceptor>());
        });
        return services.AddSimpleEfCore<TContext>();
    }

    /// <summary>Registers logging components only. Attach the interceptor explicitly, or use the combined registration overload.</summary>
    public static IServiceCollection AddSimpleEfSqlLogging(this IServiceCollection services,
        Action<SimpleSqlLoggingOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddLogging();
        var options = services.AddOptions<SimpleSqlLoggingOptions>();
        if (configure is not null) options.Configure(configure);
        options.Validate(x => x.SlowCommandThreshold >= TimeSpan.Zero, "SlowCommandThreshold must not be negative.")
            .Validate(x => !x.LogParameterValues || x.ParameterValueFormatter is not null,
                "ParameterValueFormatter is required when logging parameter values.")
            .Validate(x => x.MaxSqlLength > 0 && x.MaxParametersLength > 0, "Log length limits must be positive.");
        services.TryAddSingleton<SimpleSqlLoggingInterceptor>();
        return services;
    }

    public static IServiceCollection AddSimpleEfCore<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(x => x.ServiceType == typeof(ISimpleDbContext)))
            throw new InvalidOperationException("Only one default Simple EF Core context can be registered.");
        services.AddScoped<ISimpleDbContext, SimpleDbContext<TContext>>();
        services.AddScoped(typeof(ISimpleBasicRepository<>), typeof(SimpleBasicRepository<>));
        services.AddScoped<ISimpleUnitOfWork, EfUnitOfWork>();
        return services;
    }
}
