using MarketDunas.Api.Modules.Catalog;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Infrastructure.Errors;

/// <summary>Página de una lista. Los límites son los mismos en todas las rutas.</summary>
public static class Paging
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;

    public static FieldErrors Validate(int page, int pageSize)
    {
        var errors = new FieldErrors();
        if (page < 1 || (long)page * pageSize > int.MaxValue)
        {
            errors["page"] = "Está fuera de rango.";
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            errors["pageSize"] = $"Debe estar entre 1 y {MaxPageSize}.";
        }

        return errors;
    }

    public static ProblemHttpResult ToQueryProblem(this FieldErrors errors) => errors.ToProblem("invalid_query", "Hay parámetros de consulta que corregir.");

    /// <summary>Cuenta y lee la página pedida. <paramref name="ordered"/> debe traer un orden estable; <paramref name="otherErrors"/> son los de sus filtros.</summary>
    public static async Task<IResult> PageAsync<TRow, TItem>(
        this IQueryable<TRow> ordered,
        int page,
        int pageSize,
        Func<IQueryable<TRow>, CancellationToken, Task<List<TItem>>> read,
        CancellationToken cancellationToken,
        FieldErrors? otherErrors = null)
    {
        var errors = Validate(page, pageSize);
        foreach (var (field, message) in otherErrors ?? [])
        {
            errors[field] = message;
        }

        return errors.Count > 0
            ? errors.ToQueryProblem()
            : TypedResults.Ok(new PageResponse<TItem>(
                await read(ordered.Skip((page - 1) * pageSize).Take(pageSize), cancellationToken), page, pageSize, await ordered.CountAsync(cancellationToken)));
    }
}
