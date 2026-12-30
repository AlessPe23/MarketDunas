using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using MarketDunas.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Access;

/// <summary>Sesión con cookie cifrada, inaccesible para JavaScript. La cuenta y sus permisos se releen en cada solicitud.</summary>
public static class SessionCookies
{
    public const string PermissionClaim = "permission";
    private const string StampClaim = "stamp";
    private const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;

    public static void Configure(CookieAuthenticationOptions options)
    {
        options.Cookie.Name = "marketdunas.session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        // En desarrollo local se usa http; con HTTPS (D17) la cookie pasa a ser «Secure» por sí sola.
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(10);
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context => Status(context.Response, StatusCodes.Status401Unauthorized);
        options.Events.OnRedirectToAccessDenied = context => Status(context.Response, StatusCodes.Status403Forbidden);
        options.Events.OnValidatePrincipal = ValidateAsync;
    }

    public static int UserId(this ClaimsPrincipal principal) =>
        int.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);

    public static Task SignInAsync(HttpContext context, User user) =>
        context.SignInAsync(Scheme, CreatePrincipal(user, []));

    /// <summary>Desactivar la cuenta o cambiar su contraseña cierra las sesiones abiertas; un cambio de rol se aplica al momento.</summary>
    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<MarketDunasDbContext>();
        var id = context.Principal!.UserId();
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.Id == id && candidate.IsActive, context.HttpContext.RequestAborted);
        if (user is null || context.Principal!.FindFirstValue(StampClaim) != Stamp(user))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(Scheme);
            return;
        }

        context.ReplacePrincipal(CreatePrincipal(user, await PermissionsAsync(db, id, context.HttpContext.RequestAborted)));
    }

    public static Task<List<string>> PermissionsAsync(MarketDunasDbContext db, int userId, CancellationToken cancellationToken) =>
        db.UserRoles.Where(userRole => userRole.UserId == userId).SelectMany(userRole => userRole.Role!.Permissions)
            .Select(permission => permission.Permission).Distinct().OrderBy(permission => permission).ToListAsync(cancellationToken);

    private static ClaimsPrincipal CreatePrincipal(User user, IEnumerable<string> permissions) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, user.UserName),
                new Claim(StampClaim, Stamp(user)),
                .. permissions.Select(permission => new Claim(PermissionClaim, permission)),
            ],
            Scheme));

    private static string Stamp(User user) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(user.PasswordHash)))[..32];

    private static Task Status(HttpResponse response, int status)
    {
        response.StatusCode = status;
        return Task.CompletedTask;
    }
}
