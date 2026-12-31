namespace MarketDunas.Api.Modules.Access;

// Sin cuentas ni contraseñas predeterminadas. Los permisos de cada rol son datos administrables: los perfiles
// definitivos dependen de D9.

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

/// <summary>
/// Sesión abierta. La cookie solo lleva su identificador: al cerrarla aquí, ninguna copia de esa cookie vuelve a servir.
/// </summary>
public sealed class UserSession
{
    public Guid Id { get; set; }
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public User? User { get; set; }
}

public sealed class Role
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public ICollection<UserRole> UserRoles { get; } = [];
    public ICollection<RolePermission> Permissions { get; } = [];
}

public sealed class UserRole
{
    public int UserId { get; set; }
    public int RoleId { get; set; }
    public User? User { get; set; }
    public Role? Role { get; set; }
}

/// <summary>Permiso concedido a un rol. Los códigos posibles están en <see cref="AccessPermissions"/>.</summary>
public sealed class RolePermission
{
    public int RoleId { get; set; }
    public required string Permission { get; set; }
}
