using MarketDunas.Api.Infrastructure.Errors;

namespace MarketDunas.Api.Infrastructure.Security;

/// <summary>
/// Protección contra solicitudes falsificadas (CSRF): toda operación que modifica datos debe llevar una cabecera propia.
/// Un formulario o una página de otro origen no puede enviarla, porque la API no habilita CORS. Complementa a la cookie
/// <c>SameSite=Strict</c>.
/// </summary>
public sealed class RequestOriginGuard(RequestDelegate next)
{
    public const string Header = "X-MarketDunas";

    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;
        if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method) && !context.Request.Headers.ContainsKey(Header))
        {
            await ApiProblems.Create(StatusCodes.Status403Forbidden, "missing_app_header", "La solicitud no proviene de la aplicación.")
                .ExecuteAsync(context);
            return;
        }

        await next(context);
    }
}
