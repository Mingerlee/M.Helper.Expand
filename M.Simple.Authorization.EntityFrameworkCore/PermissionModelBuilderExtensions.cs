using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace M.Simple.Authorization.EntityFrameworkCore;

public static class PermissionModelBuilderExtensions
{
    /// <summary>注册权限表。复用外部角色系统时 includeRoles=false，省略两张角色表。</summary>
    public static ModelBuilder AddSimpleAuthorization(this ModelBuilder modelBuilder, bool includeRoles = true)
    {
        var resources = Table<PermissionResourceEntity>(modelBuilder, "auth_resource");
        resources.Property(x => x.Code).HasMaxLength(128).IsRequired();
        resources.Property(x => x.Name).HasMaxLength(256).IsRequired();
        resources.HasIndex(x => x.Code).IsUnique();

        var actions = Table<PermissionActionEntity>(modelBuilder, "auth_action");
        actions.Property(x => x.Code).HasMaxLength(128).IsRequired();
        actions.Property(x => x.Name).HasMaxLength(256).IsRequired();
        actions.HasIndex(x => new { x.ResourceId, x.Code }).IsUnique();
        actions.HasOne<PermissionResourceEntity>().WithMany().HasForeignKey(x => x.ResourceId).OnDelete(DeleteBehavior.Restrict);

        var roleGrants = Table<PermissionRoleGrantEntity>(modelBuilder, "auth_role_grant");
        roleGrants.Property(x => x.TenantId).HasMaxLength(128).IsRequired();
        roleGrants.Property(x => x.RoleId).HasMaxLength(128).IsRequired();
        roleGrants.HasIndex(x => new { x.TenantId, x.RoleId, x.ActionId }).IsUnique();
        roleGrants.HasOne<PermissionActionEntity>().WithMany().HasForeignKey(x => x.ActionId).OnDelete(DeleteBehavior.Restrict);

        var subjectGrants = Table<PermissionSubjectGrantEntity>(modelBuilder, "auth_subject_grant");
        subjectGrants.Property(x => x.TenantId).HasMaxLength(128).IsRequired();
        subjectGrants.Property(x => x.SubjectType).HasMaxLength(32).IsRequired();
        subjectGrants.Property(x => x.SubjectId).HasMaxLength(128).IsRequired();
        subjectGrants.HasIndex(x => new { x.TenantId, x.SubjectType, x.SubjectId, x.ActionId }).IsUnique();
        subjectGrants.HasOne<PermissionActionEntity>().WithMany().HasForeignKey(x => x.ActionId).OnDelete(DeleteBehavior.Restrict);

        var scopes = Table<PermissionGrantScopeEntity>(modelBuilder, "auth_grant_scope");
        scopes.ToTable("auth_grant_scope", table => table.HasCheckConstraint("CK_auth_scope_owner",
            "(role_grant_id IS NOT NULL AND subject_grant_id IS NULL) OR (role_grant_id IS NULL AND subject_grant_id IS NOT NULL)"));
        scopes.Property(x => x.RoleGrantId).HasColumnName("role_grant_id");
        scopes.Property(x => x.SubjectGrantId).HasColumnName("subject_grant_id");
        scopes.Property(x => x.RuleCode).HasMaxLength(128).IsRequired();
        scopes.Property(x => x.ParametersJson).IsRequired();
        scopes.HasOne<PermissionRoleGrantEntity>().WithMany().HasForeignKey(x => x.RoleGrantId).OnDelete(DeleteBehavior.Cascade);
        scopes.HasOne<PermissionSubjectGrantEntity>().WithMany().HasForeignKey(x => x.SubjectGrantId).OnDelete(DeleteBehavior.Cascade);

        if (includeRoles)
        {
            var roles = Table<PermissionRoleEntity>(modelBuilder, "auth_role");
            roles.Property(x => x.TenantId).HasMaxLength(128).IsRequired();
            roles.Property(x => x.RoleId).HasMaxLength(128).IsRequired();
            roles.Property(x => x.Code).HasMaxLength(128).IsRequired();
            roles.Property(x => x.Name).HasMaxLength(256).IsRequired();
            roles.HasAlternateKey(x => new { x.TenantId, x.RoleId });
            roles.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            var links = Table<PermissionSubjectRoleEntity>(modelBuilder, "auth_subject_role");
            links.Property(x => x.TenantId).HasMaxLength(128).IsRequired();
            links.Property(x => x.SubjectType).HasMaxLength(32).IsRequired();
            links.Property(x => x.SubjectId).HasMaxLength(128).IsRequired();
            links.Property(x => x.RoleId).HasMaxLength(128).IsRequired();
            links.HasIndex(x => new { x.TenantId, x.SubjectType, x.SubjectId, x.RoleId }).IsUnique();
            links.HasOne<PermissionRoleEntity>().WithMany().HasForeignKey(x => new { x.TenantId, x.RoleId })
                .HasPrincipalKey(x => new { x.TenantId, x.RoleId }).OnDelete(DeleteBehavior.Restrict);
            roleGrants.HasOne<PermissionRoleEntity>().WithMany().HasForeignKey(x => new { x.TenantId, x.RoleId })
                .HasPrincipalKey(x => new { x.TenantId, x.RoleId }).OnDelete(DeleteBehavior.Restrict);
        }
        return modelBuilder;
    }

    private static EntityTypeBuilder<T> Table<T>(ModelBuilder builder, string name) where T : PermissionEntity
    {
        var entity = builder.Entity<T>();
        // 公共属性复用不构成 EF 实体继承层级，各表独立存储。
        entity.HasBaseType((Type?)null);
        entity.ToTable(name);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.CreatedBy).HasMaxLength(128);
        entity.Property(x => x.ModifiedBy).HasMaxLength(128);
        return entity;
    }
}
