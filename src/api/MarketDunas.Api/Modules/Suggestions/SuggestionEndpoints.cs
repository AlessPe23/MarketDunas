using System.Security.Claims;
using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using MarketDunas.Api.Modules.Access;
using MarketDunas.Api.Modules.Forecasting;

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
        routes.MapGet("/purchase-suggestions", (MarketDunasDbContext db, SuggestionService service, CancellationToken cancellationToken, bool? decided = null, int page = 1, int pageSize = Paging.DefaultPageSize) =>
        {
            var query = db.PurchaseSuggestions.Where(suggestion => decided == null || (suggestion.Decision != null) == decided);
            return (decided == true ? query.OrderByDescending(suggestion => suggestion.Decision!.Id) : query.OrderByDescending(suggestion => suggestion.Id))
                .PageAsync(page, pageSize, service.ReadAsync, cancellationToken);
        });

        var manage = routes.MapGroup("/purchase-suggestions").RequireAuthorization(AccessPermissions.ManageSuggestions);
        manage.MapPost("/requests", async (SuggestionCreateRequest request, SuggestionService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.RequestAsync(request, user.UserId(), cancellationToken)).ToOk());
        manage.MapPost("/{id:long}/decision", async (long id, DecisionRequest request, SuggestionService service, ClaimsPrincipal user, CancellationToken cancellationToken) =>
            (await service.DecideAsync(id, request, user.UserId(), cancellationToken)).ToOk());
    }
}
