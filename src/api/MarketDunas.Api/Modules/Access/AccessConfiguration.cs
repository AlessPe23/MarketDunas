using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MarketDunas.Api.Modules.Access;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("User");
        builder.Property(user => user.UserName).HasMaxLength(50);
        builder.Property(user => user.DisplayName).HasMaxLength(100);
        builder.Property(user => user.PasswordHash).HasMaxLength(500);
        builder.HasIndex(user => user.UserName).IsUnique().HasDatabaseName("UQ_User_UserName");
    }
}

public sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Role");
        builder.Property(role => role.Name).HasMaxLength(50);
        builder.HasIndex(role => role.Name).IsUnique().HasDatabaseName("UQ_Role_Name");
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
