using System.Net;
using MarketDunas.Api.Infrastructure.Errors;

namespace MarketDunas.Api.Infrastructure.Security;

/// <summary>
/// Protección temporal: todavía no existe inicio de sesión ni permisos (D9 pendiente), así que la API solo arranca en
/// desarrollo o pruebas y solo atiende a este mismo equipo. Retirarla cuando el módulo Access autentique y autorice.
/// </summary>
public sealed class LocalDevelopmentOnly(RequestDelegate next)
{
    public const string TestingEnvironment = "Testing";

    public static void EnsureAllowed(IHostEnvironment environment)
    {
        if (!environment.IsDevelopment() && !environment.IsEnvironment(TestingEnvironment))
        {
            throw new InvalidOperationException(
                "La API aún no tiene autenticación ni permisos (D9 pendiente): solo puede ejecutarse en Development o Testing.");
        }
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // La dirección es nula únicamente en el servidor de pruebas en memoria.
        if (context.Connection.RemoteIpAddress is { } address && !IPAddress.IsLoopback(address))
        {
            await ApiProblems.Create(StatusCodes.Status403Forbidden, "local_only", "La API solo acepta conexiones de este equipo.")
                .ExecuteAsync(context);
            return;
        }

        await next(context);
    }
}
