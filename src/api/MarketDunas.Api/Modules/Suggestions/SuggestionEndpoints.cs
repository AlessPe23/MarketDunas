using System.Security.Claims;
using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Modules.Catalog;
using MarketDunas.Api.Modules.Forecasting;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Suggestions;

public static class SuggestionEndpoints
{
    public static IServiceCollection AddSuggestionsModule(this IServiceCollection services) =>
        // Único punto que conoce la implementación del motor de predicción.
        services.AddScoped<IForecastProvider, StoredForecastProvider>().AddScoped<SuggestionService>();

    public static void MapSuggestionEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/forecasts/status", async (IForecastProvider provider, CancellationToken cancellationToken) =>
        {
            var summary = await provider.GetSummaryAsync(cancellationToken);
            return new
            {
                Status = summary.Status == ForecastStatus.Available ? "available" : "not_integrated",
                summary.Model,
                Metrics = summary.Metrics.Select(metric => new { metric.Name, Value = metric.Value.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) }),
            };
        });
        // decided=false: por evaluar; decided=true: historial de decisiones.
        routes.MapGet("/purchase-suggestions", (
            MarketDunasDbContext db, SuggestionService service, CancellationToken cancellationToken,
            bool? decided = null, string? search = null, string sort = "-date", int page = 1, int pageSize = Paging.DefaultPageSize) =>
        {
            var errors = new FieldErrors();
            var query = db.PurchaseSuggestions.Where(suggestion => decided == null || (suggestion.Decision != null) == decided);
            if (!string.IsNullOrWhiteSpace(search))
            {
                const string ignoreAccents = CatalogLimits.SearchCollation;
                var term = FieldErrors.Collapse(search);
                query = query.Where(suggestion =>
                    EF.Functions.Collate(suggestion.Product!.Name, ignoreAccents).Contains(term)
                    || EF.Functions.Collate(suggestion.Product.Code, ignoreAccents).Contains(term)
                    || EF.Functions.Collate(suggestion.Product.Brand!, ignoreAccents).Contains(term)
                    || EF.Functions.Collate(suggestion.Product.Supplier!.Name, ignoreAccents).Contains(term)
                    || suggestion.Product.Barcodes.Any(barcode => barcode.Code.Contains(term)));
            }

            // La fecha es la de la decisión en el historial y la de la solicitud en lo pendiente. El identificador desempata.
            var ordered = (sort, decided) switch
            {
                ("-date", true) => query.OrderByDescending(suggestion => suggestion.Decision!.Id),
                ("date", true) => query.OrderBy(suggestion => suggestion.Decision!.Id),
                ("-date", _) => query.OrderByDescending(suggestion => suggestion.Id),
                ("date", _) => query.OrderBy(suggestion => suggestion.Id),
                ("name", _) => query.OrderBy(suggestion => suggestion.Product!.Name).ThenByDescending(suggestion => suggestion.Id),
                ("-name", _) => query.OrderByDescending(suggestion => suggestion.Product!.Name).ThenByDescending(suggestion => suggestion.Id),
                _ => null,
            };
            if (ordered is null)
            {
                errors["sort"] = "Usa date, -date, name o -name.";
            }

            return (ordered ?? query.OrderBy(suggestion => suggestion.Id)).PageAsync(page, pageSize, service.ReadAsync, cancellationToken, errors);
        });
        // Índice mínimo de lo pendiente, sin límite: sirve para contarlas, recorrerlas y saber qué productos ya tienen una.
        routes.MapGet("/purchase-suggestions/pending", (MarketDunasDbContext db, CancellationToken cancellationToken) =>
            db.PurchaseSuggestions.Where(suggestion => suggestion.Decision == null).OrderByDescending(suggestion => suggestion.Id)
                .Select(suggestion => new { suggestion.Id, suggestion.ProductId }).ToListAsync(cancellationToken));
        routes.MapGet("/purchase-suggestions/{id:long}", async (long id, MarketDunasDbContext db, SuggestionService service, CancellationToken cancellationToken) =>
            (await service.ReadAsync(db.PurchaseSuggestions.Where(suggestion => suggestion.Id == id), cancellationToken)) is [var suggestion]
                ? TypedResults.Ok(suggestion)
                : (IResult)SuggestionService.NotFound());

        var manage = routes.MapGroup("/purchase-suggestions").RequireAuthorization(AccessPermissions.ManageSuggestions);
        manage.MapPost("/requests", async (SuggestionCreateRequest request, SuggestionService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.RequestAsync(request, user.UserId(), cancellationToken)).ToOk());
        manage.MapPost("/{id:long}/decision", async (long id, DecisionRequest request, SuggestionService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.DecideAsync(id, request, user.UserId(), cancellationToken)).ToOk());
    }
}
