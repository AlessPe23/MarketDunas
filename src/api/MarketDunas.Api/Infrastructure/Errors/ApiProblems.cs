using Microsoft.AspNetCore.Http.HttpResults;

namespace MarketDunas.Api.Infrastructure.Errors;

/// <summary>Errores en formato ProblemDetails, con un <c>code</c> estable y un título en español.</summary>
public static class ApiProblems
{
    public static IServiceCollection AddApiProblems(this IServiceCollection services) =>
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            if (problem.Extensions.ContainsKey("code"))
            {
                return;
            }

            // Errores que genera el propio framework (JSON mal formado, ruta inexistente, excepción no controlada).
            var (code, title) = problem.Status switch
            {
                StatusCodes.Status400BadRequest => ("invalid_request", "La solicitud no tiene el formato esperado."),
                StatusCodes.Status401Unauthorized => ("not_authenticated", "Inicia sesión para continuar."),
                StatusCodes.Status403Forbidden => ("not_allowed", "Tu cuenta no tiene permiso para esta operación."),
                StatusCodes.Status404NotFound => ("not_found", "El recurso no existe."),
                StatusCodes.Status405MethodNotAllowed => ("method_not_allowed", "La operación no está permitida en esta ruta."),
                StatusCodes.Status413PayloadTooLarge => ("payload_too_large", "El contenido supera el tamaño permitido."),
                StatusCodes.Status415UnsupportedMediaType => ("unsupported_media_type", "El contenido debe enviarse como JSON."),
                >= 500 => ("internal_error", "Ocurrió un error interno."),
                _ => ("request_failed", "No se pudo procesar la solicitud."),
            };
            problem.Title = title;
            problem.Extensions["code"] = code;
        });

    public static ProblemHttpResult Create(int status, string code, string title, IDictionary<string, string>? errors = null)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = code };
        if (errors is { Count: > 0 })
        {
            extensions["errors"] = errors;
        }

        return TypedResults.Problem(statusCode: status, title: title, extensions: extensions);
    }
}
