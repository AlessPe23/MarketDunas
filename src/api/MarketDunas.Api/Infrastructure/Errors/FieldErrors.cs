using Microsoft.AspNetCore.Http.HttpResults;

namespace MarketDunas.Api.Infrastructure.Errors;

/// <summary>Errores de validación por campo. Comparte las comprobaciones de texto entre los módulos.</summary>
public sealed class FieldErrors : Dictionary<string, string>
{
    /// <summary>Texto obligatorio, sin espacios sobrantes.</summary>
    public string Required(string field, string? value, int maxLength)
    {
        var text = Collapse(value);
        if (text.Length == 0)
        {
            this[field] = "Es obligatorio.";
        }

        return Limit(field, text, maxLength);
    }

    /// <summary>Texto opcional: vacío equivale a no indicado.</summary>
    public string? Optional(string field, string? value, int maxLength)
    {
        var text = Collapse(value);
        return text.Length == 0 ? null : Limit(field, text, maxLength);
    }

    public ProblemHttpResult ToProblem(string code, string title) =>
        ApiProblems.Create(StatusCodes.Status400BadRequest, code, title, this);

    public static string Collapse(string? value) =>
        value is null ? "" : string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private string Limit(string field, string text, int maxLength)
    {
        if (text.Length > maxLength)
        {
            this[field] = $"No puede superar {maxLength} caracteres.";
        }

        return text;
    }
}
