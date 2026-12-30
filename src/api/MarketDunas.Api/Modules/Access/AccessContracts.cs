namespace MarketDunas.Api.Modules.Access;

public sealed record PermissionResponse(string Code, string Name, string Description);

public sealed record SetupRequest(string? UserName, string? DisplayName, string? Password);

public sealed record LoginRequest(string? UserName, string? Password);

public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);

public sealed record ResetPasswordRequest(string? NewPassword);

public sealed record CreateUserRequest(string? UserName, string? DisplayName, string? Password, IReadOnlyList<int>? RoleIds);

public sealed record UpdateUserRequest(string? DisplayName, bool? IsActive, IReadOnlyList<int>? RoleIds);

public sealed record RoleRequest(string? Name, IReadOnlyList<string>? Permissions);

public sealed record SessionUser(int Id, string UserName, string DisplayName, IReadOnlyList<string> Permissions);

/// <summary><c>needsSetup</c>: todavía no existe ninguna cuenta y hay que crear la primera.</summary>
public sealed record SessionResponse(bool NeedsSetup, SessionUser? User);

public sealed record UserResponse(int Id, string UserName, string DisplayName, bool IsActive, IReadOnlyList<int> RoleIds);

public sealed record RoleResponse(int Id, string Name, IReadOnlyList<string> Permissions, int Users);
