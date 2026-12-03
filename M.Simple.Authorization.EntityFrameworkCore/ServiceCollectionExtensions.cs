using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace M.Simple.Authorization.EntityFrameworkCore;

public static class ServiceCollectionExtensions
{
    /// <summary>注册查询过滤及核心服务；授权来源可由宿主自行实现。</summary>
    public static IServiceCollection AddSimpleAuthorizationEntityFrameworkCore(this IServiceCollection services)
    {
        services.TryAddScoped<ISubjectRoleProvider, EmptySubjectRoleProvider>();
        services.TryAddSingleton<IPermissionMergePolicy, DefaultPermissionMergePolicy>();
        services.TryAddScoped<IPermissionService, PermissionService>();
        services.TryAddScoped<IDataScopeService, EfDataScopeService>();
        return services;
    }

    /// <summary>采用默认权限存储。外部角色适配时 useBuiltInRoles=false，并注册自己的角色来源。</summary>
    public static IServiceCollection AddSimpleAuthorizationStore<TContext>(this IServiceCollection services, bool useBuiltInRoles = true)
        where TContext : DbContext
    {
        services.AddSimpleAuthorizationEntityFrameworkCore();
        services.TryAddScoped<IPermissionDefinitionProvider, EfPermissionDefinitionProvider<TContext>>();
        services.TryAddScoped<IPermissionGrantStore, EfPermissionGrantStore<TContext>>();
        if (useBuiltInRoles)
        {
            services.Replace(ServiceDescriptor.Scoped<ISubjectRoleProvider, EfSubjectRoleProvider<TContext>>());
        }
        return services;
    }

    public static IServiceCollection AddDataScope<T>(this IServiceCollection services, string resource,
        Func<IServiceProvider, DataScopeMapping<T>> mapping) where T : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resource);
        ArgumentNullException.ThrowIfNull(mapping);
        services.AddScoped(provider => new ResourceDataScopeMapping<T>(resource, mapping(provider)));
        return services;
    }
}
