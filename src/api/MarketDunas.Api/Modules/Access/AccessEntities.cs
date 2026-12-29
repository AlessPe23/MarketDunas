namespace MarketDunas.Api.Modules.Access;

// Solo persistencia. Sin cuentas, roles ni contraseñas predeterminadas: los perfiles y permisos dependen de D9.

public sealed class User
{
    public int Id { get; set; }
    public required string UserName { get; set; }
    public required string DisplayName { get; set; }

    /// <summary>Resultado de un algoritmo de hash para contraseñas; nunca la contraseña.</summary>
    public required string PasswordHash { get; set; }

    public bool IsActive { get; set; } = true;
    public ICollection<UserRole> UserRoles { get; } = [];
}

public sealed class Role
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public ICollection<UserRole> UserRoles { get; } = [];
}

public sealed class UserRole
{
    public int UserId { get; set; }
    public int RoleId { get; set; }
    public User? User { get; set; }
    public Role? Role { get; set; }
}
