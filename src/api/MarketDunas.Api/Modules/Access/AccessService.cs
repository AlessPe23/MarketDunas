using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MarketDunas.Api.Modules.Access;

public sealed class AccessService(MarketDunasDbContext db, IPasswordHasher<User> hasher, LoginThrottle throttle, TimeProvider clock)
{
    private const int UserNameLength = 50;
    private const int DisplayNameLength = 100;
    private const int RoleNameLength = 50;
    private const string AdministratorRole = "Administrador";
    private const int MinPassword = 10;
    private const int MaxPassword = 128;

    /// <summary>Hash de relleno: iguala el tiempo de respuesta cuando la cuenta no existe.</summary>
    private static readonly string DummyHash = new PasswordHasher<User>().HashPassword(Blank(), Guid.NewGuid().ToString());

    public async Task<bool> NeedsSetupAsync(CancellationToken cancellationToken) => !await db.Users.AnyAsync(cancellationToken);

    /// <summary>Primera cuenta: solo mientras no exista ninguna. Recibe un rol con todos los permisos para poder administrar el resto.</summary>
    public async Task<Outcome<User>> SetupAsync(SetupRequest request, CancellationToken cancellationToken)
    {
        var (user, errors) = NewUser(request.UserName, request.DisplayName, request.Password);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        await using var transaction = await BeginExclusiveAsync(cancellationToken);
        if (!await NeedsSetupAsync(cancellationToken))
        {
            return ApiProblems.Create(StatusCodes.Status409Conflict, "already_configured", "El sistema ya tiene una cuenta. Inicia sesión.");
        }

        // Una base restaurada sin cuentas puede conservar sus roles: el nombre es único, así que se reutiliza.
        var role = await db.Roles.Include(candidate => candidate.Permissions).SingleOrDefaultAsync(candidate => candidate.Name == AdministratorRole, cancellationToken)
            ?? new Role { Name = AdministratorRole };
        foreach (var code in AccessPermissions.All.Select(permission => permission.Code).Except(role.Permissions.Select(permission => permission.Permission)).ToList())
        {
            role.Permissions.Add(new RolePermission { Permission = code });
        }

        user.UserRoles.Add(new UserRole { Role = role });
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return user;
    }

    public async Task<Outcome<User>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var name = FieldErrors.Collapse(request.UserName);
        var password = request.Password ?? "";
        if (name.Length > UserNameLength || password.Length > MaxPassword)
        {
            return WrongCredentials();
        }

        if (throttle.IsPaused(name))
        {
            return ApiProblems.Create(StatusCodes.Status429TooManyRequests, "login_paused", "Demasiados intentos fallidos. Espera cinco minutos.");
        }

        var user = await db.Users.SingleOrDefaultAsync(candidate => candidate.UserName == name, cancellationToken);
        var result = hasher.VerifyHashedPassword(user ?? Blank(), user?.PasswordHash ?? DummyHash, password);
        if (user is null || !user.IsActive || result == PasswordVerificationResult.Failed)
        {
            throttle.Failed(name);
            return WrongCredentials();
        }

        throttle.Succeeded(name);
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            // Es la misma contraseña con un hash más reciente: no se registra en el historial como un cambio.
            var previous = user.PasswordHash;
            var renewed = hasher.HashPassword(user, password);
            if (await db.Users.Where(candidate => candidate.Id == user.Id && candidate.PasswordHash == previous)
                .ExecuteUpdateAsync(update => update.SetProperty(candidate => candidate.PasswordHash, renewed), cancellationToken) == 1)
            {
                await db.Entry(user).ReloadAsync(cancellationToken);
            }
        }

        return user;
    }

    public async Task<Outcome<User>> ChangePasswordAsync(int id, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleAsync(candidate => candidate.Id == id, cancellationToken);
        var errors = new FieldErrors();
        if ((request.CurrentPassword?.Length ?? 0) > MaxPassword
            || hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword ?? "") == PasswordVerificationResult.Failed)
        {
            errors["currentPassword"] = "No coincide con tu contraseña actual.";
        }

        return await SetPasswordAsync(user, request.NewPassword, errors, cancellationToken);
    }

    public async Task<Outcome<User>> ResetPasswordAsync(int id, ResetPasswordRequest request, CancellationToken cancellationToken) =>
        await db.Users.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken) is { } user
            ? await SetPasswordAsync(user, request.NewPassword, [], cancellationToken)
            : UserNotFound();

    public async Task<Outcome<User>> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var (user, errors) = NewUser(request.UserName, request.DisplayName, request.Password);
        var roleIds = await ValidRolesAsync(request.RoleIds, errors, cancellationToken);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        foreach (var roleId in roleIds)
        {
            user.UserRoles.Add(new UserRole { RoleId = roleId });
        }

        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate(UserConfiguration.UniqueNameIndex))
        {
            return ApiProblems.Create(StatusCodes.Status409Conflict, "user_name_exists", "Ya existe una cuenta con ese nombre de usuario.");
        }

        return user;
    }

    public async Task<Outcome<User>> UpdateUserAsync(int id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var displayName = errors.Required("displayName", request.DisplayName, DisplayNameLength);
        if (request.IsActive is null)
        {
            errors["isActive"] = "Es obligatorio.";
        }

        var roleIds = await ValidRolesAsync(request.RoleIds, errors, cancellationToken);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        await using var transaction = await BeginExclusiveAsync(cancellationToken);
        var user = await db.Users.Include(candidate => candidate.UserRoles).SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (user is null)
        {
            return UserNotFound();
        }

        user.DisplayName = displayName;
        user.IsActive = request.IsActive!.Value;
        if (!user.IsActive)
        {
            await EndSessionsAsync(user.Id, cancellationToken);
        }

        foreach (var removed in user.UserRoles.Where(userRole => !roleIds.Contains(userRole.RoleId)).ToList())
        {
            user.UserRoles.Remove(removed);
        }

        foreach (var added in roleIds.Except(user.UserRoles.Select(userRole => userRole.RoleId)).ToList())
        {
            user.UserRoles.Add(new UserRole { RoleId = added });
        }

        await db.SaveChangesAsync(cancellationToken);
        if (!await HasAdministratorAsync(cancellationToken))
        {
            return NoAdministrator();
        }

        await transaction.CommitAsync(cancellationToken);
        return user;
    }

    /// <summary>Crea (id nulo) o edita un rol con su lista completa de permisos.</summary>
    public async Task<Outcome<Role>> SaveRoleAsync(int? id, RoleRequest request, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var name = errors.Required("name", request.Name, RoleNameLength);
        var permissions = (request.Permissions ?? []).Distinct().ToList();
        if (request.Permissions is null || permissions.Exists(permission => !AccessPermissions.Exists(permission)))
        {
            errors["permissions"] = "Contiene un permiso desconocido.";
        }

        if (errors.Count > 0)
        {
            return errors.ToProblem("invalid_role", "Hay datos del rol que corregir.");
        }

        await using var transaction = await BeginExclusiveAsync(cancellationToken);
        var role = id is null
            ? new Role { Name = name }
            : await db.Roles.Include(candidate => candidate.Permissions).SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (role is null)
        {
            return ApiProblems.Create(StatusCodes.Status404NotFound, "role_not_found", "El rol no existe.");
        }

        if (id is null)
        {
            db.Roles.Add(role);
        }

        role.Name = name;
        foreach (var removed in role.Permissions.Where(permission => !permissions.Contains(permission.Permission)).ToList())
        {
            role.Permissions.Remove(removed);
        }

        foreach (var added in permissions.Except(role.Permissions.Select(permission => permission.Permission)).ToList())
        {
            role.Permissions.Add(new RolePermission { Permission = added });
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate(RoleConfiguration.UniqueNameIndex))
        {
            return ApiProblems.Create(StatusCodes.Status409Conflict, "role_name_exists", "Ya existe un rol con ese nombre.");
        }

        if (!await HasAdministratorAsync(cancellationToken))
        {
            return NoAdministrator();
        }

        await transaction.CommitAsync(cancellationToken);
        return role;
    }

    /// <summary>
    /// Los cambios de acceso se hacen de uno en uno: así dos solicitudes simultáneas no crean dos primeras cuentas ni quitan
    /// a la vez a las dos últimas personas que administran. El turno se libera al terminar la transacción.
    /// </summary>
    private async Task<IDbContextTransaction> BeginExclusiveAsync(CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"""
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = 'MarketDunas.Access', @LockMode = 'Exclusive', @LockTimeout = 15000;
            IF @result < 0 THROW 50000, 'No se obtuvo el turno para modificar los accesos.', 1;
            """, cancellationToken);
        return transaction;
    }

    /// <summary>Alguien activo debe poder administrar los accesos; de lo contrario nadie podría corregirlos.</summary>
    private Task<bool> HasAdministratorAsync(CancellationToken cancellationToken) =>
        db.UserRoles.AnyAsync(
            userRole => userRole.User!.IsActive && userRole.Role!.Permissions.Any(permission => permission.Permission == AccessPermissions.ManageAccess),
            cancellationToken);

    private async Task<Outcome<User>> SetPasswordAsync(User user, string? password, FieldErrors errors, CancellationToken cancellationToken)
    {
        CheckPassword("newPassword", password, user.UserName, errors);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        user.PasswordHash = hasher.HashPassword(user, password!);
        await EndSessionsAsync(user.Id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return user;
    }

    /// <summary>Marca como cerradas todas las sesiones de la cuenta; se guarda junto con el cambio que lo motiva.</summary>
    private async Task EndSessionsAsync(int userId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var session in await db.UserSessions.Where(session => session.UserId == userId && session.EndedAt == null).ToListAsync(cancellationToken))
        {
            session.EndedAt = now;
        }
    }

    private (User User, FieldErrors Errors) NewUser(string? userName, string? displayName, string? password)
    {
        var errors = new FieldErrors();
        var name = errors.Required("userName", userName, UserNameLength);
        if (name.Contains(' '))
        {
            errors["userName"] = "No puede contener espacios.";
        }

        var user = new User { UserName = name, DisplayName = errors.Required("displayName", displayName, DisplayNameLength), PasswordHash = "" };
        CheckPassword("password", password, name, errors);
        if (errors.Count == 0)
        {
            user.PasswordHash = hasher.HashPassword(user, password!);
        }

        return (user, errors);
    }

    private static void CheckPassword(string field, string? password, string userName, FieldErrors errors)
    {
        if (password is null || password.Length is < MinPassword or > MaxPassword)
        {
            errors[field] = $"Debe tener entre {MinPassword} y {MaxPassword} caracteres.";
        }
        else if (userName.Length > 0 && password.Contains(userName, StringComparison.OrdinalIgnoreCase))
        {
            errors[field] = "No puede contener el nombre de usuario.";
        }
    }

    private async Task<List<int>> ValidRolesAsync(IReadOnlyList<int>? roleIds, FieldErrors errors, CancellationToken cancellationToken)
    {
        var ids = (roleIds ?? []).Distinct().ToList();
        if (ids.Count == 0 || await db.Roles.CountAsync(role => ids.Contains(role.Id), cancellationToken) != ids.Count)
        {
            errors["roleIds"] = "Elige al menos un rol existente.";
        }

        return ids;
    }

    private static User Blank() => new() { UserName = "", DisplayName = "", PasswordHash = "" };

    private static ProblemHttpResult Invalid(FieldErrors errors) => errors.ToProblem("invalid_user", "Hay datos de la cuenta que corregir.");

    private static ProblemHttpResult WrongCredentials() =>
        ApiProblems.Create(StatusCodes.Status401Unauthorized, "wrong_credentials", "El usuario o la contraseña no son correctos.");

    private static ProblemHttpResult UserNotFound() =>
        ApiProblems.Create(StatusCodes.Status404NotFound, "user_not_found", "La cuenta no existe.");

    private static ProblemHttpResult NoAdministrator() =>
        ApiProblems.Create(StatusCodes.Status409Conflict, "last_administrator", "Debe quedar al menos una cuenta activa que administre los accesos.");
}
