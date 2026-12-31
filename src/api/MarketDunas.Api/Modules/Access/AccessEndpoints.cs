using System.Security.Claims;
using MarketDunas.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Access;

public static class AccessEndpoints
{
    public static IServiceCollection AddAccessModule(this IServiceCollection services)
    {
        services.AddSingleton<LoginThrottle>();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<AccessService>();
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(SessionCookies.Configure);

        var authorization = services.AddAuthorizationBuilder()
            // Todo exige sesión salvo lo que se marque como anónimo.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        foreach (var permission in AccessPermissions.All)
        {
            authorization.AddPolicy(permission.Code, policy => policy.RequireClaim(SessionCookies.PermissionClaim, permission.Code));
        }

        return services;
    }

    public static void MapAccessEndpoints(this IEndpointRouteBuilder routes)
    {
        var auth = routes.MapGroup("/auth");
        auth.MapGet("/session", async (ClaimsPrincipal principal, AccessService service, MarketDunasDbContext db, CancellationToken cancellationToken) =>
            principal.Identity?.IsAuthenticated == true
                ? new SessionResponse(false, await SessionUserAsync(db, principal.UserId(), cancellationToken))
                : new SessionResponse(await service.NeedsSetupAsync(cancellationToken), null)).AllowAnonymous();
        auth.MapPost("/setup", async (SetupRequest request, AccessService service, MarketDunasDbContext db, HttpContext context, CancellationToken cancellationToken) =>
            await OpenSessionAsync(await service.SetupAsync(request, cancellationToken), db, context, cancellationToken)).AllowAnonymous();
        auth.MapPost("/login", async (LoginRequest request, AccessService service, MarketDunasDbContext db, HttpContext context, CancellationToken cancellationToken) =>
            await OpenSessionAsync(await service.LoginAsync(request, cancellationToken), db, context, cancellationToken)).AllowAnonymous();
        auth.MapPost("/logout", async (HttpContext context, MarketDunasDbContext db, TimeProvider clock, CancellationToken cancellationToken) =>
        {
            await SessionCookies.EndAsync(context, db, clock, cancellationToken);
            await context.SignOutAsync();
            return TypedResults.NoContent();
        }).AllowAnonymous();
        auth.MapPost("/password", async (ChangePasswordRequest request, AccessService service, MarketDunasDbContext db, HttpContext context, CancellationToken cancellationToken) =>
            await OpenSessionAsync(await service.ChangePasswordAsync(context.User.UserId(), request, cancellationToken), db, context, cancellationToken));

        var admin = routes.MapGroup("").RequireAuthorization(AccessPermissions.ManageAccess);
        admin.MapGet("/permissions", () => AccessPermissions.All);
        admin.MapGet("/roles", async (MarketDunasDbContext db, CancellationToken cancellationToken) =>
            await db.Roles.OrderBy(role => role.Name)
                .Select(role => new RoleResponse(role.Id, role.Name, role.Permissions.Select(permission => permission.Permission).ToList(), role.UserRoles.Count))
                .ToListAsync(cancellationToken));
        admin.MapPost("/roles", async (RoleRequest request, AccessService service, CancellationToken cancellationToken) =>
            await SaveRoleAsync(null, request, service, cancellationToken));
        admin.MapPut("/roles/{id:int}", async (int id, RoleRequest request, AccessService service, CancellationToken cancellationToken) =>
            await SaveRoleAsync(id, request, service, cancellationToken));
        admin.MapGet("/users", async (MarketDunasDbContext db, CancellationToken cancellationToken) =>
            await db.Users.OrderBy(user => user.DisplayName).ThenBy(user => user.Id)
                .Select(user => new UserResponse(user.Id, user.UserName, user.DisplayName, user.IsActive, user.UserRoles.Select(userRole => userRole.RoleId).ToList()))
                .ToListAsync(cancellationToken));
        admin.MapPost("/users", async (CreateUserRequest request, AccessService service, CancellationToken cancellationToken) =>
        {
            var result = await service.CreateUserAsync(request, cancellationToken);
            return result.Value is { } user ? TypedResults.Created($"/api/v1/users/{user.Id}", ToResponse(user)) : (IResult)result.Problem!;
        });
        admin.MapPut("/users/{id:int}", async (int id, UpdateUserRequest request, AccessService service, CancellationToken cancellationToken) =>
        {
            var result = await service.UpdateUserAsync(id, request, cancellationToken);
            return result.Value is { } user ? TypedResults.Ok(ToResponse(user)) : (IResult)result.Problem!;
        });
        admin.MapPost("/users/{id:int}/password", async (int id, ResetPasswordRequest request, AccessService service, CancellationToken cancellationToken) =>
            (await service.ResetPasswordAsync(id, request, cancellationToken)).Problem is { } problem ? problem : (IResult)TypedResults.NoContent());
    }

    private static async Task<IResult> OpenSessionAsync(Infrastructure.Errors.Outcome<User> result, MarketDunasDbContext db, HttpContext context, CancellationToken cancellationToken)
    {
        if (result.Value is not { } user)
        {
            return result.Problem!;
        }

        await SessionCookies.SignInAsync(context, db, context.RequestServices.GetRequiredService<TimeProvider>(), user, cancellationToken);
        return TypedResults.Ok(new SessionResponse(false, await SessionUserAsync(db, user.Id, cancellationToken)));
    }

    private static async Task<SessionUser> SessionUserAsync(MarketDunasDbContext db, int id, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().SingleAsync(candidate => candidate.Id == id, cancellationToken);
        return new SessionUser(user.Id, user.UserName, user.DisplayName, await SessionCookies.PermissionsAsync(db, id, cancellationToken));
    }

    private static async Task<IResult> SaveRoleAsync(int? id, RoleRequest request, AccessService service, CancellationToken cancellationToken)
    {
        var result = await service.SaveRoleAsync(id, request, cancellationToken);
        return result.Value is { } role
            ? TypedResults.Ok(new { role.Id, role.Name, Permissions = role.Permissions.Select(permission => permission.Permission) })
            : result.Problem!;
    }

    private static UserResponse ToResponse(User user) =>
        new(user.Id, user.UserName, user.DisplayName, user.IsActive, [.. user.UserRoles.Select(userRole => userRole.RoleId)]);
}
