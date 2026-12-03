using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace M.Simple.Authorization.EntityFrameworkCore;

public sealed class EfPermissionDefinitionProvider<TContext>(TContext db) : IPermissionDefinitionProvider where TContext : DbContext
{
    public async Task<PermissionResource?> FindAsync(string resource, CancellationToken cancellationToken = default)
    {
        var row = await db.Set<PermissionResourceEntity>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Code == resource, cancellationToken);
        if (row == null) return null;
        var actions = await db.Set<PermissionActionEntity>().AsNoTracking().Where(x => x.ResourceId == row.Id)
            .Select(x => new PermissionAction(x.Code, x.Name, x.ScopeRequired, x.Enabled)).ToArrayAsync(cancellationToken);
        return new(row.Code, row.Name, actions, row.Enabled);
    }
}

public sealed class EfSubjectRoleProvider<TContext>(TContext db) : ISubjectRoleProvider where TContext : DbContext
{
    public async Task<IReadOnlyCollection<string>> GetRoleIdsAsync(PermissionSubject subject, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        return await (from link in db.Set<PermissionSubjectRoleEntity>().AsNoTracking()
                      join role in db.Set<PermissionRoleEntity>().AsNoTracking()
                          on new { link.TenantId, link.RoleId } equals new { role.TenantId, role.RoleId }
                      where link.TenantId == subject.TenantId && link.SubjectId == subject.Id && link.SubjectType == subject.Type
                          && role.Enabled && (link.ValidFromUtc == null || link.ValidFromUtc <= now)
                          && (link.ValidToUtc == null || link.ValidToUtc > now)
                      select link.RoleId).Distinct().ToArrayAsync(cancellationToken);
    }
}

public sealed class EfPermissionGrantStore<TContext>(TContext db) : IPermissionGrantStore where TContext : DbContext
{
    public async Task<IReadOnlyCollection<PermissionGrant>> GetGrantsAsync(
        PermissionSubject subject, IReadOnlyCollection<string> roleIds, string resource, string action,
        CancellationToken cancellationToken = default)
    {
        var actionId = await (from operation in db.Set<PermissionActionEntity>().AsNoTracking()
                              join page in db.Set<PermissionResourceEntity>().AsNoTracking() on operation.ResourceId equals page.Id
                              where page.Code == resource && operation.Code == action && page.Enabled && operation.Enabled
                              select (Guid?)operation.Id).SingleOrDefaultAsync(cancellationToken);
        if (actionId == null) return Array.Empty<PermissionGrant>();
        var ids = roleIds.Distinct().ToArray();
        var roleGrants = await db.Set<PermissionRoleGrantEntity>().AsNoTracking()
            .Where(x => x.TenantId == subject.TenantId && x.ActionId == actionId && ids.Contains(x.RoleId))
            .ToArrayAsync(cancellationToken);
        var userGrants = await db.Set<PermissionSubjectGrantEntity>().AsNoTracking()
            .Where(x => x.TenantId == subject.TenantId && x.ActionId == actionId && x.SubjectType == subject.Type && x.SubjectId == subject.Id)
            .ToArrayAsync(cancellationToken);
        var roleGrantIds = roleGrants.Select(x => x.Id).ToArray();
        var userGrantIds = userGrants.Select(x => x.Id).ToArray();
        var scopes = await db.Set<PermissionGrantScopeEntity>().AsNoTracking()
            .Where(x => (x.RoleGrantId.HasValue && roleGrantIds.Contains(x.RoleGrantId.Value))
                || (x.SubjectGrantId.HasValue && userGrantIds.Contains(x.SubjectGrantId.Value)))
            .ToArrayAsync(cancellationToken);
        DataScope Scope(DataScopeMode mode, Guid id, bool role) => new(mode, scopes
            .Where(x => role ? x.RoleGrantId == id : x.SubjectGrantId == id)
            .Select(x => new DataScopeClause(x.RuleCode, Parse(x.ParametersJson))).ToArray());
        return roleGrants.Select(x => new PermissionGrant($"role:{x.RoleId}", x.Effect, Scope(x.ScopeMode, x.Id, true)))
            .Concat(userGrants.Select(x => new PermissionGrant($"subject:{subject.Type}:{subject.Id}", x.Effect, Scope(x.ScopeMode, x.Id, false))))
            .ToArray();
    }

    private static JsonElement Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new PermissionConfigurationException("Invalid data scope JSON.");
        }
    }
}
