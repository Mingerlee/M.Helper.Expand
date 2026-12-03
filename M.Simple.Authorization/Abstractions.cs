namespace M.Simple.Authorization;

public interface IPermissionDefinitionProvider
{
    Task<PermissionResource?> FindAsync(string resource, CancellationToken cancellationToken = default);
}

/// <summary>由宿主读取有效的用户角色；必须同时限定主体类型和租户。</summary>
public interface ISubjectRoleProvider
{
    Task<IReadOnlyCollection<string>> GetRoleIdsAsync(PermissionSubject subject, CancellationToken cancellationToken = default);
}

/// <summary>只读取给定主体、角色、租户与资源操作的有效授权。</summary>
public interface IPermissionGrantStore
{
    Task<IReadOnlyCollection<PermissionGrant>> GetGrantsAsync(
        PermissionSubject subject, IReadOnlyCollection<string> roleIds,
        string resource, string action, CancellationToken cancellationToken = default);
}

public interface IPermissionMergePolicy
{
    PermissionDecision Merge(PermissionAction action, IReadOnlyCollection<PermissionGrant> grants);
}

public interface IPermissionService
{
    Task<PermissionDecision> EvaluateAsync(PermissionSubject subject, string resource, string action, CancellationToken cancellationToken = default);
    Task AuthorizeAsync(PermissionSubject subject, string resource, string action, CancellationToken cancellationToken = default);
    Task<PermissionCapabilities> GetCapabilitiesAsync(PermissionSubject subject, string resource, CancellationToken cancellationToken = default);
}

/// <summary>可选缓存装饰器的失效契约。首版默认不缓存，避免授权变更产生旧权限。</summary>
public interface IPermissionChangeNotifier
{
    Task SubjectChangedAsync(PermissionSubject subject, CancellationToken cancellationToken = default);
    Task RoleChangedAsync(string tenantId, string roleId, CancellationToken cancellationToken = default);
}

public sealed class EmptySubjectRoleProvider : ISubjectRoleProvider
{
    public Task<IReadOnlyCollection<string>> GetRoleIdsAsync(PermissionSubject subject, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyCollection<string>>(Array.Empty<string>());
    }
}

/// <summary>用于代码声明权限目录。重复编码在启动时报告。</summary>
public sealed class PermissionCatalog : IPermissionDefinitionProvider
{
    private readonly IReadOnlyDictionary<string, PermissionResource> _resources;

    public PermissionCatalog(params PermissionResource[] resources)
    {
        foreach (var resource in resources)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(resource.Code);
            foreach (var action in resource.Actions)
                ArgumentException.ThrowIfNullOrWhiteSpace(action.Code);
            if (resource.Actions.Select(x => x.Code).Distinct(StringComparer.Ordinal).Count() != resource.Actions.Count)
                throw new PermissionConfigurationException($"Duplicate actions: {resource.Code}.");
        }
        _resources = resources.ToDictionary(x => x.Code, x => x with { Actions = x.Actions.ToArray() }, StringComparer.Ordinal);
    }

    public Task<PermissionResource?> FindAsync(string resource, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_resources.GetValueOrDefault(resource));
    }
}
