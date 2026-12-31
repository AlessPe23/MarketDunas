using MarketDunas.Api.Infrastructure.Errors;

namespace MarketDunas.Api.Infrastructure;

/// <summary>Los días de los filtros y del panel son días de Perú; las fechas se guardan en UTC. Perú no usa horario de verano.</summary>
public static class PeruTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(-5);

    public static DateTime StartUtc(DateOnly day) => DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue) - Offset, DateTimeKind.Utc);

    /// <summary>Convierte un rango de días, ambos incluidos, en [inicio, fin) UTC. Si no es válido anota el error y no filtra.</summary>
    public static (DateTime? Start, DateTime? End) Range(DateOnly? from, DateOnly? to, FieldErrors errors)
    {
        foreach (var (field, day) in new[] { ("from", from), ("to", to) })
        {
            if (day is { Year: < 2000 or > 2100 })
            {
                errors[field] = "Está fuera de rango.";
            }
        }

        if (errors.Count == 0 && from > to)
        {
            errors["to"] = "Debe ser igual o posterior a la fecha inicial.";
        }

        return errors.Count > 0 ? (null, null) : (from is { } first ? StartUtc(first) : null, to is { } last ? StartUtc(last.AddDays(1)) : null);
    }
}
