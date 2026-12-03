namespace M.Simple.Authorization;

/// <summary>拒绝优先；允许范围取并集；无有效允许授权时拒绝。</summary>
public sealed class DefaultPermissionMergePolicy : IPermissionMergePolicy
{
    public PermissionDecision Merge(PermissionAction action, IReadOnlyCollection<PermissionGrant> grants)
    {
        // 验证所有授权，避免 All 授权掩盖损坏的范围配置。
        foreach (var grant in grants)
        {
            if (!Enum.IsDefined(grant.Effect) || !Enum.IsDefined(grant.Scope.Mode))
                throw new PermissionConfigurationException($"Invalid grant: {grant.Source}.");
            if (grant.Effect == PermissionEffect.Deny)
            {
                if (grant.Scope.Mode != DataScopeMode.None || grant.Scope.Clauses.Count != 0)
                    throw new PermissionConfigurationException("Deny grants cannot contain a data scope.");
                continue;
            }
            if (action.ScopeRequired && grant.Scope.Mode == DataScopeMode.None)
                throw new PermissionConfigurationException($"A data scope is required: {grant.Source}.");
            if (grant.Scope.Mode == DataScopeMode.Restricted &&
                (grant.Scope.Clauses.Count == 0 || grant.Scope.Clauses.Any(x => string.IsNullOrWhiteSpace(x.Rule))))
                throw new PermissionConfigurationException($"Restricted scope requires valid clauses: {grant.Source}.");
            if (grant.Scope.Mode != DataScopeMode.Restricted && grant.Scope.Clauses.Count != 0)
                throw new PermissionConfigurationException($"Only Restricted scopes may contain clauses: {grant.Source}.");
        }
        var denies = grants.Where(x => x.Effect == PermissionEffect.Deny).ToArray();
        if (denies.Length != 0)
            return new(false, "ExplicitDeny", DataScope.None, action.ScopeRequired, denies.Select(x => x.Source).ToArray());
        var allows = grants.Where(x => x.Effect == PermissionEffect.Allow).ToArray();
        if (allows.Length == 0)
            return new(false, "NotGranted", DataScope.None, action.ScopeRequired, Array.Empty<string>());
        var scope = !action.ScopeRequired || allows.Any(x => x.Scope.Mode == DataScopeMode.All)
            ? DataScope.All
            : new DataScope(DataScopeMode.Restricted, allows.SelectMany(x => x.Scope.Clauses).ToArray());
        return new(true, "Granted", scope, action.ScopeRequired, allows.Select(x => x.Source).Distinct().ToArray());
    }
}

/// <summary>统一计算页面、按钮和数据范围；可用于 Web 或后台任务。</summary>
public sealed class PermissionService(
    IPermissionDefinitionProvider definitions,
    ISubjectRoleProvider roles,
    IPermissionGrantStore grants,
    IPermissionMergePolicy mergePolicy) : IPermissionService
{
    public async Task<PermissionDecision> EvaluateAsync(PermissionSubject subject, string resource, string action, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject.Type);
        ArgumentNullException.ThrowIfNull(subject.TenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(resource);
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        var definition = await definitions.FindAsync(resource, cancellationToken);
        var operation = definition?.Actions.SingleOrDefault(x => x.Code == action);
        if (definition is not { Enabled: true } || operation is not { Enabled: true })
            return new(false, "UnknownOrDisabledPermission", DataScope.None, false, Array.Empty<string>());
        var roleIds = await roles.GetRoleIdsAsync(subject, cancellationToken);
        var entries = await grants.GetGrantsAsync(subject, roleIds, resource, action, cancellationToken);
        return mergePolicy.Merge(operation, entries);
    }

    public async Task AuthorizeAsync(PermissionSubject subject, string resource, string action, CancellationToken cancellationToken = default)
    {
        var decision = await EvaluateAsync(subject, resource, action, cancellationToken);
        if (!decision.Allowed)
            throw new PermissionDeniedException(resource, action, decision.Reason);
    }

    public async Task<PermissionCapabilities> GetCapabilitiesAsync(PermissionSubject subject, string resource, CancellationToken cancellationToken = default)
    {
        var definition = await definitions.FindAsync(resource, cancellationToken);
        var actions = new List<string>();
        if (definition is { Enabled: true })
        {
            foreach (var action in definition.Actions.Where(x => x.Enabled))
                if ((await EvaluateAsync(subject, resource, action.Code, cancellationToken)).Allowed)
                    actions.Add(action.Code);
        }
        return new(resource, actions.Contains("access", StringComparer.Ordinal), actions);
    }
}
