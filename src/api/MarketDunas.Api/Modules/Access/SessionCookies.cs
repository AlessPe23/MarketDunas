using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using MarketDunas.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Access;

/// <summary>
/// Sesión con cookie cifrada, inaccesible para JavaScript. La sesión, la cuenta y sus permisos se releen en cada solicitud,
/// así que cerrarla en el servidor vale también para una copia de la cookie.
/// </summary>
public static class SessionCookies
{
    public const string PermissionClaim = "permission";
    private const string StampClaim = "stamp";
    private const string SessionClaim = "session";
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

    /// <summary>Abre una sesión nueva y cierra la que tuviera ese navegador.</summary>
    public static async Task SignInAsync(HttpContext context, MarketDunasDbContext db, TimeProvider clock, User user, CancellationToken cancellationToken)
    {
        await EndAsync(context, db, clock, cancellationToken);
        var session = new UserSession { Id = Guid.NewGuid(), UserId = user.Id, CreatedAt = clock.GetUtcNow().UtcDateTime };
        db.UserSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        await context.SignInAsync(Scheme, CreatePrincipal(user, session.Id, []));
    }

    /// <summary>Cierra en el servidor la sesión de la solicitud, si tiene una.</summary>
    public static async Task EndAsync(HttpContext context, MarketDunasDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (SessionId(context.User) is { } id)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            await db.UserSessions.Where(session => session.Id == id && session.EndedAt == null)
                .ExecuteUpdateAsync(update => update.SetProperty(session => session.EndedAt, now), cancellationToken);
        }
    }

    private static Guid? SessionId(ClaimsPrincipal principal) => Guid.TryParse(principal.FindFirstValue(SessionClaim), out var id) ? id : null;

    /// <summary>Desactivar la cuenta o cambiar su contraseña cierra las sesiones abiertas; un cambio de rol se aplica al momento.</summary>
    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<MarketDunasDbContext>();
        // Una cookie anterior a este control no indica su sesión: se rechaza y basta con volver a entrar.
        var sessionId = SessionId(context.Principal!);
        var user = sessionId is null ? null : await db.UserSessions.AsNoTracking()
            .Where(session => session.Id == sessionId && session.EndedAt == null && session.User!.IsActive)
            .Select(session => session.User).SingleOrDefaultAsync(context.HttpContext.RequestAborted);
        if (user is null || context.Principal!.FindFirstValue(StampClaim) != Stamp(user))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(Scheme);
            return;
        }

        context.ReplacePrincipal(CreatePrincipal(user, sessionId!.Value, await PermissionsAsync(db, user.Id, context.HttpContext.RequestAborted)));
    }

    public static Task<List<string>> PermissionsAsync(MarketDunasDbContext db, int userId, CancellationToken cancellationToken) =>
        db.UserRoles.Where(userRole => userRole.UserId == userId).SelectMany(userRole => userRole.Role!.Permissions)
            .Select(permission => permission.Permission).Distinct().OrderBy(permission => permission).ToListAsync(cancellationToken);

    private static ClaimsPrincipal CreatePrincipal(User user, Guid sessionId, IEnumerable<string> permissions) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, user.UserName),
                new Claim(StampClaim, Stamp(user)),
                new Claim(SessionClaim, sessionId.ToString()),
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
