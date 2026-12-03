using System.Text.Json;

namespace M.Simple.Authorization;

/// <summary>授权主体。空租户表示显式使用单租户模式，不能用作跨租户通配符。</summary>
public sealed record PermissionSubject(string Id, string Type = "user", string TenantId = "");

public enum PermissionEffect { Allow = 1, Deny = 2 }
public enum DataScopeMode { None = 0, All = 1, Restricted = 2 }

/// <summary>已注册规则及其参数。参数只包含数据，不得包含 SQL。</summary>
public sealed record DataScopeClause(string Rule, JsonElement Parameters)
{
    public static DataScopeClause Create<T>(string rule, T parameters) =>
        new(rule, JsonSerializer.SerializeToElement(parameters));
}

public sealed record DataScope(DataScopeMode Mode, IReadOnlyList<DataScopeClause> Clauses)
{
    public static DataScope All { get; } = new(DataScopeMode.All, Array.Empty<DataScopeClause>());
    public static DataScope None { get; } = new(DataScopeMode.None, Array.Empty<DataScopeClause>());
}

public sealed record PermissionAction(string Code, string Name, bool ScopeRequired = false, bool Enabled = true);
public sealed record PermissionResource(string Code, string Name, IReadOnlyList<PermissionAction> Actions, bool Enabled = true);

/// <summary>存储层为本次资源、操作返回的授权。Source 用于解释授权来源。</summary>
public sealed record PermissionGrant(string Source, PermissionEffect Effect, DataScope Scope);

public sealed record PermissionDecision(
    bool Allowed,
    string Reason,
    DataScope Scope,
    bool ScopeRequired,
    IReadOnlyList<string> Sources);

public sealed record PermissionCapabilities(string Resource, bool CanAccess, IReadOnlyList<string> Actions);

public sealed class PermissionConfigurationException(string message) : InvalidOperationException(message);

public sealed class PermissionDeniedException(string resource, string action, string reason)
    : UnauthorizedAccessException($"Permission denied: {resource}/{action} ({reason}).");
