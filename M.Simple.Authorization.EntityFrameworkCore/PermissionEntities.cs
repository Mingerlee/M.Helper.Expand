namespace M.Simple.Authorization.EntityFrameworkCore;

public abstract class PermissionEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? CreatedBy { get; set; }
    public DateTime? ModifiedAtUtc { get; set; }
    public string? ModifiedBy { get; set; }
}

public sealed class PermissionResourceEntity : PermissionEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

public sealed class PermissionActionEntity : PermissionEntity
{
    public Guid ResourceId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool ScopeRequired { get; set; }
    public bool Enabled { get; set; } = true;
}

public sealed class PermissionRoleEntity : PermissionEntity
{
    // 字符串主键支持与宿主现有角色 ID 使用同一契约。
    public string RoleId { get; set; } = "";
    public string TenantId { get; set; } = "";
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

public sealed class PermissionSubjectRoleEntity : PermissionEntity
{
    public string TenantId { get; set; } = "";
    public string SubjectType { get; set; } = "user";
    public string SubjectId { get; set; } = "";
    public string RoleId { get; set; } = "";
    public DateTime? ValidFromUtc { get; set; }
    public DateTime? ValidToUtc { get; set; }
}

public sealed class PermissionRoleGrantEntity : PermissionEntity
{
    public string TenantId { get; set; } = "";
    public string RoleId { get; set; } = "";
    public Guid ActionId { get; set; }
    public PermissionEffect Effect { get; set; } = PermissionEffect.Allow;
    public DataScopeMode ScopeMode { get; set; } = DataScopeMode.All;
}

public sealed class PermissionSubjectGrantEntity : PermissionEntity
{
    public string TenantId { get; set; } = "";
    public string SubjectType { get; set; } = "user";
    public string SubjectId { get; set; } = "";
    public Guid ActionId { get; set; }
    public PermissionEffect Effect { get; set; } = PermissionEffect.Allow;
    public DataScopeMode ScopeMode { get; set; } = DataScopeMode.All;
}

public sealed class PermissionGrantScopeEntity : PermissionEntity
{
    public Guid? RoleGrantId { get; set; }
    public Guid? SubjectGrantId { get; set; }
    public string RuleCode { get; set; } = "";
    public string ParametersJson { get; set; } = "{}";
}
