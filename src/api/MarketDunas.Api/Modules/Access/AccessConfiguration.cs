using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MarketDunas.Api.Modules.Access;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public const string UniqueNameIndex = "UQ_User_UserName";

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("User");
        builder.Property(user => user.UserName).HasMaxLength(50);
        builder.Property(user => user.DisplayName).HasMaxLength(100);
        builder.Property(user => user.PasswordHash).HasMaxLength(500);
        builder.HasIndex(user => user.UserName).IsUnique().HasDatabaseName(UniqueNameIndex);
    }
}

public sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> builder)
    {
        builder.ToTable("UserSession");
        builder.Property(session => session.Id).ValueGeneratedNever();
        builder.HasIndex(session => session.UserId).HasDatabaseName("IX_UserSession_Open").HasFilter("[EndedAt] IS NULL");
        builder.HasOne(session => session.User).WithMany().HasForeignKey(session => session.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public const string UniqueNameIndex = "UQ_Role_Name";

    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Role");
        builder.Property(role => role.Name).HasMaxLength(50);
        builder.HasIndex(role => role.Name).IsUnique().HasDatabaseName(UniqueNameIndex);
    }
}

public sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("UserRole");
        builder.HasKey(userRole => new { userRole.UserId, userRole.RoleId });
        builder.HasOne(userRole => userRole.User).WithMany(user => user.UserRoles)
            .HasForeignKey(userRole => userRole.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(userRole => userRole.Role).WithMany(role => role.UserRoles)
            .HasForeignKey(userRole => userRole.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("RolePermission");
        builder.HasKey(permission => new { permission.RoleId, permission.Permission });
        builder.Property(permission => permission.Permission).HasMaxLength(50);
        builder.HasOne<Role>().WithMany(role => role.Permissions).HasForeignKey(permission => permission.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}
