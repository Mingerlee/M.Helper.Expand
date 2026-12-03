using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace M.Simple.Authorization.AspNetCore;

public sealed class PermissionIdentityOptions
{
    public string SubjectIdClaimType { get; set; } = ClaimTypes.NameIdentifier;
    public string SubjectTypeClaimType { get; set; } = "subject_type";
    public string DefaultSubjectType { get; set; } = "user";
    public string TenantIdClaimType { get; set; } = "tenant_id";
    public bool RequireTenantId { get; set; }
}

public interface IPermissionSubjectAccessor
{
    PermissionSubject? GetSubject(ClaimsPrincipal principal);
    PermissionSubject? Current { get; }
}

/// <summary>仅使用认证系统验证后的身份声明，不读取请求头中的用户或租户信息。</summary>
public sealed class ClaimsPermissionSubjectAccessor(IHttpContextAccessor http, IOptions<PermissionIdentityOptions> options) : IPermissionSubjectAccessor
{
    public PermissionSubject? Current => http.HttpContext == null ? null : GetSubject(http.HttpContext.User);

    public PermissionSubject? GetSubject(ClaimsPrincipal principal)
    {
        var settings = options.Value;
        // 同一次身份中的主体和租户必须配对，避免组合不同认证身份的声明。
        var identity = principal.Identities.FirstOrDefault(x => x.IsAuthenticated
            && !string.IsNullOrWhiteSpace(x.FindFirst(settings.SubjectIdClaimType)?.Value));
        if (identity == null) return null;
        var id = identity.FindFirst(settings.SubjectIdClaimType)!.Value;
        var tenant = identity.FindFirst(settings.TenantIdClaimType)?.Value ?? "";
        if (settings.RequireTenantId && string.IsNullOrWhiteSpace(tenant)) return null;
        var type = identity.FindFirst(settings.SubjectTypeClaimType)?.Value ?? settings.DefaultSubjectType;
        if (string.IsNullOrWhiteSpace(type)) return null;
        return new(id, type, tenant);
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class RequirePermissionAttribute : AuthorizeAttribute
{
    public RequirePermissionAttribute(string resource, string action)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resource);
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        Policy = PermissionPolicies.Name(resource, action);
    }
}

public static class PermissionPolicies
{
    internal const string Prefix = "M.Simple.Permission:";
    public static string Name(string resource, string action) => Prefix + Uri.EscapeDataString(resource) + "/" + Uri.EscapeDataString(action);
}

public sealed record PermissionRequirement(string Resource, string Action) : IAuthorizationRequirement;

/// <summary>生成权限策略；普通命名策略、默认策略和回退策略仍交给 ASP.NET Core。</summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith(PermissionPolicies.Prefix, StringComparison.Ordinal))
            return base.GetPolicyAsync(policyName);
        var parts = policyName[PermissionPolicies.Prefix.Length..].Split('/');
        if (parts.Length != 2 || parts.Any(string.IsNullOrWhiteSpace))
            throw new PermissionConfigurationException("Invalid permission policy.");
        return Task.FromResult<AuthorizationPolicy?>(new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionRequirement(Uri.UnescapeDataString(parts[0]), Uri.UnescapeDataString(parts[1])))
            .Build());
    }
}

public sealed class PermissionAuthorizationHandler(
    IPermissionService permissions, IPermissionSubjectAccessor subjects, IHttpContextAccessor http)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var subject = subjects.GetSubject(context.User);
        if (subject == null) return;
        var cancellationToken = http.HttpContext?.RequestAborted ?? default;
        var decision = await permissions.EvaluateAsync(subject, requirement.Resource, requirement.Action, cancellationToken);
        if (decision.Allowed)
            context.Succeed(requirement);
        else
            context.Fail(new AuthorizationFailureReason(this, decision.Reason));
    }
}
