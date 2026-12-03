using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace M.Simple.Authorization.AspNetCore;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSimpleAuthorizationAspNetCore(this IServiceCollection services, Action<PermissionIdentityOptions>? configure = null)
    {
        services.AddAuthorization();
        services.AddHttpContextAccessor();
        services.AddOptions<PermissionIdentityOptions>();
        if (configure != null) services.Configure(configure);
        services.TryAddScoped<ISubjectRoleProvider, EmptySubjectRoleProvider>();
        services.TryAddSingleton<IPermissionMergePolicy, DefaultPermissionMergePolicy>();
        services.TryAddScoped<IPermissionService, PermissionService>();
        services.TryAddScoped<IPermissionSubjectAccessor, ClaimsPermissionSubjectAccessor>();
        services.Replace(ServiceDescriptor.Singleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAuthorizationHandler, PermissionAuthorizationHandler>());
        return services;
    }

    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string resource, string action) where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(new RequirePermissionAttribute(resource, action));

    /// <summary>显式映射前端能力查询接口，默认只对已认证主体开放。</summary>
    public static RouteHandlerBuilder MapSimplePermissionCapabilities(this IEndpointRouteBuilder endpoints,
        string pattern = "/permissions/{resource}") => endpoints.MapGet(pattern,
        async (string resource, IPermissionSubjectAccessor subjects, IPermissionService permissions, CancellationToken cancellationToken) =>
        {
            var subject = subjects.Current;
            if (subject == null) return Results.Unauthorized();
            return Results.Ok(await permissions.GetCapabilitiesAsync(subject, resource, cancellationToken));
        }).RequireAuthorization();
}
