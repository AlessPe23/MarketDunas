using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Forecasting;
using MarketDunas.Api.Modules.Inventory;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Suggestions;

public sealed class SuggestionService(MarketDunasDbContext db, IForecastProvider forecasts, TimeProvider clock)
{
    private const int MaxProducts = 200;

    /// <summary>
    /// Guarda la solicitud con la existencia y el pronóstico vigentes de cada producto. No calcula cantidades: la regla (D16)
    /// está pendiente, así que cada resultado explica por qué no la tiene.
    /// </summary>
    public async Task<Outcome<SuggestionCreatedResponse>> RequestAsync(SuggestionCreateRequest request, int userId, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var ids = (request.ProductIds ?? []).Distinct().ToList();
        if (ids.Count is 0 or > MaxProducts)
        {
            errors["productIds"] = $"Elige entre 1 y {MaxProducts} productos.";
        }

        if (request.ClientRequestId is not { } requestId || requestId == Guid.Empty)
        {
            errors["clientRequestId"] = "Es obligatorio.";
            requestId = Guid.Empty;
        }

        if (errors.Count > 0)
        {
            return errors.ToProblem("invalid_suggestion_request", "Hay datos de la solicitud que corregir.");
        }

        if (await FindAsync(requestId, cancellationToken) is { } previous)
        {
            return previous;
        }

        var products = await db.Products.AsNoTracking().Include(product => product.Supplier).Where(product => product.IsActive && ids.Contains(product.Id)).ToListAsync(cancellationToken);
        if (products.Count != ids.Count)
        {
            errors["productIds"] = "Hay productos que no existen o están inactivos.";
            return ApiProblems.Create(StatusCodes.Status422UnprocessableEntity, "unknown_reference", "La solicitud no se puede registrar.", errors);
        }

        var forecast = await forecasts.GetForecastAsync(new ForecastQuery(ids), cancellationToken);
        var stock = await db.StockBalances.AsNoTracking().Where(balance => ids.Contains(balance.ProductId))
            .ToDictionaryAsync(balance => balance.ProductId, balance => balance.Quantity, cancellationToken);
        var entity = new SuggestionRequest
        {
            ClientRequestId = requestId,
            RequestedByUserId = userId,
            RequestedAt = clock.GetUtcNow().UtcDateTime,
            ForecastRunId = forecast.Summary.Model?.RunId,
        };
        foreach (var product in products)
        {
            var prediction = forecast.ByProduct.GetValueOrDefault(product.Id);
            entity.Suggestions.Add(new PurchaseSuggestion
            {
                ProductId = product.Id,
                DemandForecastId = prediction?.Id,
                StockAtCalculation = stock.TryGetValue(product.Id, out var quantity) ? quantity : null,
                LeadTimeDays = product.Supplier?.LeadTimeDays,
                UnavailableReason = prediction is null ? PurchaseSuggestion.NoForecast : PurchaseSuggestion.NoRule,
            });
        }

        db.SuggestionRequests.Add(entity);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate(SuggestionRequestConfiguration.UniqueRequestIndex))
        {
            return (await FindAsync(requestId, cancellationToken))!;
        }

        return new SuggestionCreatedResponse(entity.Id, entity.Suggestions.Count);
    }

    public async Task<Outcome<SuggestionResponse>> DecideAsync(long id, DecisionRequest request, int userId, CancellationToken cancellationToken)
    {
        var suggestion = await db.PurchaseSuggestions.AsNoTracking().Include(candidate => candidate.Product!.Unit).SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (suggestion is null)
        {
            return NotFound();
        }

        var errors = new FieldErrors();
        var note = errors.Optional("note", request.Note, SuggestionDecisionConfiguration.NoteLength);
        decimal? final = null;
        switch (request.Decision)
        {
            case SuggestionDecision.Accepted when suggestion.SuggestedQuantity is not > 0:
                return ApiProblems.Create(
                    StatusCodes.Status422UnprocessableEntity, "nothing_to_accept", "Esta sugerencia no propone una cantidad. Define tú la cantidad o recházala.");
            case SuggestionDecision.Accepted:
                final = suggestion.SuggestedQuantity;
                break;
            case SuggestionDecision.Modified:
                if (Quantity.Read(request.FinalQuantity, suggestion.Product!.Unit!.AllowsFractions, out var quantity) is { } problem)
                {
                    errors["finalQuantity"] = problem;
                }

                final = quantity;
                break;
            case SuggestionDecision.Rejected:
                break;
            default:
                errors["decision"] = "Usa aceptada, modificada o rechazada.";
                break;
        }

        if (request.Decision != SuggestionDecision.Modified && request.FinalQuantity is not null)
        {
            errors["finalQuantity"] = "Solo se envía al modificar la cantidad.";
        }

        if (errors.Count > 0)
        {
            return errors.ToProblem("invalid_decision", "Hay datos de la decisión que corregir.");
        }

        db.SuggestionDecisions.Add(new SuggestionDecision
        {
            PurchaseSuggestionId = id,
            Decision = request.Decision!,
            FinalQuantity = final,
            Note = note,
            DecidedByUserId = userId,
            DecidedAt = clock.GetUtcNow().UtcDateTime,
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate(SuggestionDecisionConfiguration.UniqueSuggestionIndex))
        {
            return ApiProblems.Create(StatusCodes.Status409Conflict, "already_decided", "Esta sugerencia ya tiene una decisión registrada.");
        }

        return (await ReadAsync(db.PurchaseSuggestions.Where(candidate => candidate.Id == id), cancellationToken)).Single();
    }

    public static ProblemHttpResult NotFound() => ApiProblems.Create(StatusCodes.Status404NotFound, "suggestion_not_found", "La sugerencia no existe.");

    public async Task<List<SuggestionResponse>> ReadAsync(IQueryable<PurchaseSuggestion> query, CancellationToken cancellationToken)
    {
        var rows = await query.AsNoTracking()
            .Include(suggestion => suggestion.SuggestionRequest!.RequestedByUser)
            .Include(suggestion => suggestion.DemandForecast!.ForecastRun)
            .Include(suggestion => suggestion.Decision!.DecidedByUser)
            .ToListAsync(cancellationToken);
        return rows.ConvertAll(row => new SuggestionResponse(
            row.Id, row.SuggestionRequestId, row.SuggestionRequest!.RequestedAt, row.SuggestionRequest.RequestedByUser!.DisplayName, row.ProductId,
            Format(row.StockAtCalculation), row.LeadTimeDays, Format(row.SuggestedQuantity), row.UnavailableReason,
            row.DemandForecast is { } forecast
                ? new SuggestionForecastResponse(
                    forecast.ForecastRun!.ModelName, forecast.ForecastRun.ModelVersion, forecast.ForecastRun.GeneratedAt, forecast.PeriodStart, forecast.PeriodEnd, Quantity.Format(forecast.PredictedQuantity))
                : null,
            row.Decision is { } decision
                ? new SuggestionDecisionResponse(decision.Decision, Format(decision.FinalQuantity), decision.Note, decision.DecidedByUser!.DisplayName, decision.DecidedAt)
                : null));
    }

    private static string? Format(decimal? value) => value is { } quantity ? Quantity.Format(quantity) : null;

    private Task<SuggestionCreatedResponse?> FindAsync(Guid requestId, CancellationToken cancellationToken) =>
        db.SuggestionRequests.Where(request => request.ClientRequestId == requestId)
            .Select(request => new SuggestionCreatedResponse(request.Id, request.Suggestions.Count)).SingleOrDefaultAsync(cancellationToken);
}
